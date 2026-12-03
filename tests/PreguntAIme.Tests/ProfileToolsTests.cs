using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using PreguntAIme.Core;

namespace PreguntAIme.Tests;

public class ProfileToolsTests
{
    private static readonly ProfileTools Tools =
        new(ProfileStore.Load(Path.Combine(AppContext.BaseDirectory, "data", "profile.json")));

    [Fact]
    public void GetSummary_contains_name_and_headline()
    {
        var node = JsonNode.Parse(Tools.GetSummary().GetRawText())!;

        Assert.Equal("Jorge Collado Fuertes", node["name"]!.GetValue<string>());
        Assert.NotNull(node["headline"]);
        Assert.NotNull(node["summary"]);
        Assert.Null(node["experience"]);
    }

    [Fact]
    public void GetExperience_contains_current_company() =>
        Assert.Contains("Grupo Viajes El Corte Inglés", Tools.GetExperience().GetRawText());

    [Fact]
    public void GetExperience_marks_only_open_ended_roles_as_current()
    {
        var roles = JsonNode.Parse(Tools.GetExperience().GetRawText())!.AsArray();

        Assert.All(roles, r => Assert.Equal(r!["to"] is null, r["current"]!.GetValue<bool>()));
        Assert.Contains(roles, r => r!["current"]!.GetValue<bool>());
        Assert.Contains(roles, r => !r!["current"]!.GetValue<bool>());
    }

    [Fact]
    public void GetExperience_hides_website_board_labels_from_the_agent() =>
        Assert.DoesNotContain("boardLabel", Tools.GetExperience().GetRawText());

    [Fact]
    public void GetExperience_does_not_modify_the_stored_profile()
    {
        var store = ProfileStore.Load(Path.Combine(AppContext.BaseDirectory, "data", "profile.json"));
        _ = new ProfileTools(store).GetExperience();

        Assert.DoesNotContain("\"current\"", store.Section("experience"));
        Assert.Contains("boardLabel", store.Section("experience"));
    }

    [Fact]
    public void GetSkills_contains_csharp() =>
        Assert.Contains("\"C#\"", Tools.GetSkills().GetRawText());

    [Fact]
    public void GetEducation_includes_languages_and_certifications()
    {
        var node = JsonNode.Parse(Tools.GetEducation().GetRawText())!;

        Assert.NotNull(node["education"]);
        Assert.NotNull(node["languages"]);
        Assert.NotNull(node["certifications"]);
        Assert.Contains("Universidad Rey Juan Carlos", Tools.GetEducation().GetRawText());
    }

    [Fact]
    public void GetProjects_contains_preguntaime() =>
        Assert.Contains("PreguntAIme", Tools.GetProjects().GetRawText());

    [Fact]
    public void GetContact_contains_linkedin() =>
        Assert.Contains("linkedin.com", Tools.GetContact().GetRawText());

    [Fact]
    public async Task Tool_results_reach_the_model_as_json_objects_with_readable_accents()
    {
        var getExperience = Tools.AsAITools().Cast<AIFunction>().Single(f => f.Name == "GetExperience");

        var result = Assert.IsType<System.Text.Json.JsonElement>(await getExperience.InvokeAsync(new AIFunctionArguments()));

        // An array, not a string containing escaped JSON; accents as-is, not é.
        Assert.Equal(System.Text.Json.JsonValueKind.Array, result.ValueKind);
        Assert.Contains("Grupo Viajes El Corte Inglés", result.GetRawText());
    }

    [Fact]
    public void AsAITools_exposes_all_tools_with_descriptions()
    {
        var functions = Tools.AsAITools().Cast<AIFunction>().ToList();

        Assert.Equal(
            ["GetSummary", "GetExperience", "GetSkills", "GetEducation", "GetProjects", "GetContact"],
            functions.Select(f => f.Name));
        Assert.All(functions, f => Assert.False(string.IsNullOrWhiteSpace(f.Description)));
    }
}
