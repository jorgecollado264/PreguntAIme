using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace PreguntAIme.Core;

/// <summary>
/// Tools the PreguntAIme agent can call to read Jorge's career profile.
/// They return <see cref="JsonElement"/>, not string: a string result reaches the model double-encoded
/// (escaped quotes and "\n"), which made it echo escapes such as "Inglés" in answers.
/// </summary>
public sealed class ProfileTools(ProfileStore store)
{
    [Description("Gets Jorge's professional summary: name, headline, location, years of experience and a short bio.")]
    public JsonElement GetSummary() => ToJson(store.Sections("name", "headline", "location", "yearsOfExperience", "summary"));

    [Description("Gets Jorge's work experience: companies, roles, dates (yyyy-MM), whether each role is current, and highlights " +
        "with his achievements and figures. Use it for any question about what he did or achieved.")]
    public JsonElement GetExperience() => ToJson(store.Section("experience", PrepareRolesForAgent));

    private static void PrepareRolesForAgent(JsonNode experience)
    {
        foreach (var role in experience.AsArray().OfType<JsonObject>())
        {
            // Small models misread a past role at the current company as ongoing: state it explicitly.
            role["current"] = role["to"] is null;
            // Abbreviated labels are for the website's departures board only.
            role.Remove("boardLabel");
        }
    }

    [Description("Gets the names of Jorge's technical and leadership skills, grouped by area (backend, frontend, data, " +
        "cloud/DevOps, AI, leadership). Names only: for what he achieved with them, call GetExperience too.")]
    public JsonElement GetSkills() => ToJson(store.Section("skills"));

    [Description("Gets Jorge's education (degrees), spoken languages and certifications.")]
    public JsonElement GetEducation() => ToJson(store.Sections("education", "languages", "certifications"));

    [Description("Gets Jorge's personal projects, with descriptions and links.")]
    public JsonElement GetProjects() => ToJson(store.Section("projects"));

    [Description("Gets the public ways to contact Jorge, such as LinkedIn.")]
    public JsonElement GetContact() => ToJson(store.Section("contact"));

    public IList<AITool> AsAITools() =>
    [
        AIFunctionFactory.Create(GetSummary),
        AIFunctionFactory.Create(GetExperience),
        AIFunctionFactory.Create(GetSkills),
        AIFunctionFactory.Create(GetEducation),
        AIFunctionFactory.Create(GetProjects),
        AIFunctionFactory.Create(GetContact),
    ];

    // ProfileStore returns JSON text, or a plain "not found" message: wrap the latter as a JSON string.
    private static JsonElement ToJson(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(text);
        }
    }
}
