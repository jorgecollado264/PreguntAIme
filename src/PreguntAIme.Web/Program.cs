using System.ClientModel;
using System.ClientModel.Primitives;
using System.Threading.RateLimiting;
using Microsoft.Agents.AI;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;
using PreguntAIme.Core;
using PreguntAIme.Web;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(_ =>
    ProfileStore.Load(Path.Combine(AppContext.BaseDirectory, "data", "profile.json")));
builder.Services.AddSingleton<ProfileTools>();
builder.Services.AddSingleton(TimeProvider.System);

// Gemini (free tier) through its OpenAI-compatible endpoint. Key and model come from
// user-secrets locally and from App Settings in Azure: never from code.
builder.Services.AddSingleton<AIAgent>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var apiKey = config["Gemini:ApiKey"]
        ?? throw new InvalidOperationException("Missing configuration 'Gemini:ApiKey'. Set it with dotnet user-secrets.");
    var model = config["Gemini:Model"]
        ?? throw new InvalidOperationException("Missing configuration 'Gemini:Model'. Set it with dotnet user-secrets.");

    var options = new OpenAIClientOptions { Endpoint = new Uri("https://generativelanguage.googleapis.com/v1beta/openai/") };
    // Gemini 3 rejects tool-call follow-ups whose thought signatures the OpenAI SDK dropped: put them back.
    options.AddPolicy(new GeminiThoughtSignaturePolicy(new GeminiThoughtSignatures()), PipelinePosition.PerCall);

    var client = new OpenAIClient(new ApiKeyCredential(apiKey), options);

    return client
        .GetChatClient(model)
        .AsAIAgent(
            name: AgentInstructions.Name,
            instructions: AgentInstructions.Text,
            tools: sp.GetRequiredService<ProfileTools>().AsAITools());
});

builder.Services.AddSingleton<SessionStore>();

// The same profile tools as an MCP server at /mcp, for other agents (Claude Code, VS Code...).
// Stateless: the tools keep no state, so no MCP sessions are held in memory.
builder.Services
    .AddMcpServer(options => options.ServerInfo = new() { Name = "PreguntAIme", Version = "1.0.0" })
    .WithHttpTransport(options => options.Stateless = true)
    .WithTools<ProfileMcpTools>(ProfileMcpTools.SerializerOptions);

// Behind Azure App Service the visitor's IP and scheme arrive in X-Forwarded-For / X-Forwarded-Proto.
// The front end's IPs are not known in advance, so accept the single hop it adds from any proxy.
// Only used when "ForwardedHeaders:Enabled" is true (an App Setting in Azure; false locally).
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownProxies.Clear();
    options.KnownIPNetworks.Clear();
});

// Per client IP (the forwarded one when forwarded headers are enabled), per minute:
// 10 chat messages (each costs Gemini calls) and 30 MCP requests (no model calls, but one tool use
// takes several HTTP requests: initialize, initialized notification, tools/list, tools/call).
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("chat", context => PerIpPerMinute(context, 10));
    options.AddPolicy("mcp", context => PerIpPerMinute(context, 30));

    static RateLimitPartition<string> PerIpPerMinute(HttpContext context, int permits) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });
});

var app = builder.Build();

// Must be the first middleware, so everything after it (rate limiting included) sees the real client IP.
if (app.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
{
    app.UseForwardedHeaders();
}

// The website (wwwroot/index.html at "/").
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRateLimiter();

// Public profile for the website's departures board. It only changes on deploy: cache for 1 hour.
app.MapGet("/api/profile", (ProfileStore profile, HttpContext context) =>
{
    context.Response.Headers.CacheControl = "public, max-age=3600";
    return Results.Text(profile.ToJson(), "application/json; charset=utf-8");
});

app.MapPost("/api/chat", async (
    ChatRequest request,
    AIAgent agent,
    SessionStore sessions,
    TimeProvider time,
    ILoggerFactory loggers,
    CancellationToken ct) =>
{
    var errors = request.Validate();
    if (errors.Count > 0)
    {
        return Results.ValidationProblem(errors);
    }

    var session = await sessions.GetOrCreateAsync(request.SessionId, agent, ct);
    var events = ChatStream.RunAsync(agent, session, Turn(time, request.Message), loggers.CreateLogger("PreguntAIme.Chat"), ct);
    return TypedResults.ServerSentEvents(events);
})
.RequireRateLimiting("chat");

app.MapMcp("/mcp").RequireRateLimiting("mcp");

if (app.Environment.IsDevelopment())
{
    // Development-only test endpoint: GET /api/ask?q=... (no memory, no streaming).
    app.MapGet("/api/ask", async (string? q, AIAgent agent, TimeProvider time, CancellationToken ct) =>
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return Results.BadRequest("Query parameter 'q' is required.");
        }

        var response = await agent.RunAsync(Turn(time, q), cancellationToken: ct);
        return Results.Text(response.Text);
    });
}

app.Run();

// A user turn, preceded by today's date and a format reminder.
static ChatMessage[] Turn(TimeProvider time, string message) =>
[
    new(ChatRole.System, AgentInstructions.TurnContext(DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime))),
    new(ChatRole.User, message),
];
