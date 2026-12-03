using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Agents.AI;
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

var app = builder.Build();

app.MapGet("/", () => "PreguntAIme");

// Temporary test endpoint: GET /api/ask?q=...
app.MapGet("/api/ask", async (string? q, AIAgent agent, TimeProvider time, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(q))
    {
        return Results.BadRequest("Query parameter 'q' is required.");
    }

    var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
    ChatMessage[] messages =
    [
        new(ChatRole.System, AgentInstructions.CurrentDate(today)),
        new(ChatRole.User, q),
    ];

    var response = await agent.RunAsync(messages, cancellationToken: ct);
    return Results.Text(response.Text);
});

app.Run();
