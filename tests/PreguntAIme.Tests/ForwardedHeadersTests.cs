using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PreguntAIme.Tests;

/// <summary>
/// In-memory host tests: invalid chat bodies (400) still count for the rate limiter,
/// so Gemini is never called.
/// </summary>
public class ForwardedHeadersTests
{
    private const int PermitLimit = 10;

    [Fact]
    public async Task Enabled_rate_limiter_partitions_by_x_forwarded_for()
    {
        using var factory = CreateFactory(forwardedHeadersEnabled: true);
        using var client = factory.CreateClient();

        for (var i = 0; i < PermitLimit; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, await PostInvalidChat(client, "203.0.113.1"));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, await PostInvalidChat(client, "203.0.113.1"));
        // A different forwarded IP has its own quota.
        Assert.Equal(HttpStatusCode.BadRequest, await PostInvalidChat(client, "203.0.113.2"));
    }

    [Fact]
    public async Task Disabled_x_forwarded_for_is_ignored()
    {
        using var factory = CreateFactory(forwardedHeadersEnabled: false);
        using var client = factory.CreateClient();

        for (var i = 0; i < PermitLimit; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, await PostInvalidChat(client, "203.0.113.1"));
        }

        // Without the middleware every request shares the connection's IP, whatever the header says.
        Assert.Equal(HttpStatusCode.TooManyRequests, await PostInvalidChat(client, "203.0.113.2"));
    }

    private static WebApplicationFactory<Program> CreateFactory(bool forwardedHeadersEnabled) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Testing") // no user-secrets
            .UseSetting("ForwardedHeaders:Enabled", forwardedHeadersEnabled.ToString())
            .UseSetting("Gemini:ApiKey", "test-key")
            .UseSetting("Gemini:Model", "test-model"));

    private static async Task<HttpStatusCode> PostInvalidChat(HttpClient client, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/chat")
        {
            Content = JsonContent.Create(new { sessionId = "", message = "" }),
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);

        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
