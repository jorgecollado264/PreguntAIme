using System.ComponentModel;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace PreguntAIme.Core;

/// <summary>
/// Tools the PreguntAIme agent can call to read Jorge's career profile.
/// </summary>
public sealed class ProfileTools(ProfileStore store)
{
    [Description("Gets Jorge's professional summary: name, headline, location, years of experience and a short bio.")]
    public string GetSummary() => store.Sections("name", "headline", "location", "yearsOfExperience", "summary");

    [Description("Gets Jorge's work experience: companies, roles, dates (yyyy-MM), whether each role is current, and highlights.")]
    public string GetExperience() => store.Section("experience", PrepareRolesForAgent);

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

    [Description("Gets Jorge's technical and leadership skills, grouped by area (backend, frontend, data, cloud/DevOps, AI, leadership).")]
    public string GetSkills() => store.Section("skills");

    [Description("Gets Jorge's education (degrees), spoken languages and certifications.")]
    public string GetEducation() => store.Sections("education", "languages", "certifications");

    [Description("Gets Jorge's personal projects, with descriptions and links.")]
    public string GetProjects() => store.Section("projects");

    [Description("Gets the public ways to contact Jorge, such as LinkedIn.")]
    public string GetContact() => store.Section("contact");

    public IList<AITool> AsAITools() =>
    [
        AIFunctionFactory.Create(GetSummary),
        AIFunctionFactory.Create(GetExperience),
        AIFunctionFactory.Create(GetSkills),
        AIFunctionFactory.Create(GetEducation),
        AIFunctionFactory.Create(GetProjects),
        AIFunctionFactory.Create(GetContact),
    ];
}
