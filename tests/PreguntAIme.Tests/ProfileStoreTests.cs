using System.Text.Json.Nodes;
using PreguntAIme.Core;

namespace PreguntAIme.Tests;

public class ProfileStoreTests
{
    private static readonly ProfileStore Store = ProfileStore.Parse("""
        {
          "name": "Test Person",
          "skills": { "backend": ["C#", "ASP.NET Core"] }
        }
        """);

    [Fact]
    public void Section_existing_returns_indented_json()
    {
        var result = Store.Section("skills");

        Assert.Contains(Environment.NewLine, result);
        var node = JsonNode.Parse(result)!;
        Assert.Equal("C#", node["backend"]![0]!.GetValue<string>());
    }

    [Fact]
    public void Section_missing_returns_not_found_message()
    {
        var result = Store.Section("hobbies");

        Assert.Contains("'hobbies' not found", result);
        Assert.Contains("name, skills", result);
    }

    [Fact]
    public void Section_keeps_accents_unescaped() =>
        Assert.Contains("Inglés", ProfileStore.Parse("""{ "company": "El Corte Inglés" }""").Section("company"));

    [Fact]
    public void Sections_combines_existing_and_skips_missing()
    {
        var node = JsonNode.Parse(Store.Sections("name", "skills", "hobbies"))!.AsObject();

        Assert.Equal(["name", "skills"], node.Select(p => p.Key));
    }
}
