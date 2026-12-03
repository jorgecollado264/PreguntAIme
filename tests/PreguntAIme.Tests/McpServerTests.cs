using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace PreguntAIme.Tests;

/// <summary>
/// The /mcp endpoint, through the SDK's real MCP client over the in-memory host. No model is involved.
/// </summary>
public sealed class McpServerTests : IDisposable
{
    private readonly WebApplicationFactory<Program> factory =
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Testing") // no user-secrets
            .UseSetting("Gemini:ApiKey", "test-key")
            .UseSetting("Gemini:Model", "test-model"));

    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task Lists_the_six_read_only_profile_tools()
    {
        await using var client = await ConnectAsync();

        var tools = await client.ListToolsAsync();

        Assert.Equal(
            ["get_contact", "get_education", "get_experience", "get_projects", "get_skills", "get_summary"],
            tools.Select(t => t.Name).Order());
        Assert.All(tools, t => Assert.Contains("Jorge Collado Fuertes", t.Description));
        Assert.All(tools, t => Assert.True(t.ProtocolTool.Annotations?.ReadOnlyHint));
    }

    [Fact]
    public async Task Get_experience_returns_the_roles_prepared_for_agents()
    {
        await using var client = await ConnectAsync();

        var result = await client.CallToolAsync("get_experience");

        Assert.NotEqual(true, result.IsError);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.Contains("Grupo Viajes El Corte Inglés", text);
        Assert.Contains("\"current\"", text);
        Assert.DoesNotContain("boardLabel", text);
    }

    [Fact]
    public async Task Rate_limits_mcp_requests_per_ip()
    {
        using var http = factory.CreateClient();

        for (var i = 0; i < 30; i++)
        {
            Assert.NotEqual(HttpStatusCode.TooManyRequests, await PostPingAsync(http));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, await PostPingAsync(http));
    }

    private async Task<McpClient> ConnectAsync()
    {
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(factory.Server.BaseAddress, "/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
            },
            factory.CreateClient(),
            ownsHttpClient: true);

        return await McpClient.CreateAsync(transport);
    }

    private static async Task<HttpStatusCode> PostPingAsync(HttpClient http)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method = "ping" }),
        };
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        using var response = await http.SendAsync(request);
        return response.StatusCode;
    }
}
