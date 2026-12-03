using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PreguntAIme.Tests;

public class WebsiteTests : IClassFixture<WebsiteTests.Factory>
{
    private readonly HttpClient _client;

    public WebsiteTests(Factory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Profile_endpoint_returns_profile_json_cached_for_an_hour()
    {
        using var response = await _client.GetAsync("/api/profile");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromHours(1), response.Headers.CacheControl?.MaxAge);

        var profile = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        Assert.Contains("Grupo Viajes El Corte Inglés", profile["experience"]!.ToJsonString(
            new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }

    [Fact]
    public async Task Root_serves_the_website()
    {
        using var response = await _client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<title>PreguntAIme · Jorge Collado</title>", html);
        Assert.Contains("aria-live=\"polite\"", html);
    }

    [Theory]
    [InlineData("/css/site.css", "text/css")]
    [InlineData("/js/app.js", "text/javascript")]
    [InlineData("/fonts/BigShouldersDisplay-latin.woff2", "font/woff2")]
    [InlineData("/fonts/SchibstedGrotesk-latin.woff2", "font/woff2")]
    [InlineData("/og-image.png", "image/png")]
    public async Task Static_assets_are_served_locally(string path, string mediaType)
    {
        using var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(mediaType, response.Content.Headers.ContentType?.MediaType);
    }

    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
            .UseEnvironment("Testing")
            .UseSetting("Gemini:ApiKey", "test-key")
            .UseSetting("Gemini:Model", "test-model");
    }
}
