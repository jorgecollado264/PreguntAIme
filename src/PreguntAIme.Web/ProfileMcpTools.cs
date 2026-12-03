using System.ComponentModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using PreguntAIme.Core;

namespace PreguntAIme.Web;

/// <summary>
/// The profile tools exposed over MCP at /mcp, so other agents can read Jorge's profile.
/// Thin wrappers over <see cref="ProfileTools"/> (same data and preparation as the website's agent).
/// No model is called: these only read profile.json, which is already public at /api/profile.
/// </summary>
[McpServerToolType]
public sealed class ProfileMcpTools(ProfileTools tools)
{
    /// <summary>
    /// The SDK's options, but writing accents as-is ("Inglés", not "Inglés"): clients read the text as is.
    /// </summary>
    public static readonly JsonSerializerOptions SerializerOptions =
        new(McpJsonUtilities.DefaultOptions) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [McpServerTool(Name = "get_summary", Title = "Jorge's summary", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Gets the professional summary of Jorge Collado Fuertes, Software Engineering Manager and .NET developer " +
        "in Madrid: name, headline, location, years of experience and a short bio.")]
    public JsonElement GetSummary() => tools.GetSummary();

    [McpServerTool(Name = "get_experience", Title = "Jorge's work experience", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Gets the work experience of Jorge Collado Fuertes: companies, roles, dates (yyyy-MM), whether each role " +
        "is current, and highlights with his achievements and figures.")]
    public JsonElement GetExperience() => tools.GetExperience();

    [McpServerTool(Name = "get_skills", Title = "Jorge's skills", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Gets the technical and leadership skills of Jorge Collado Fuertes, grouped by area (backend, frontend, " +
        "data, cloud/DevOps, AI, leadership).")]
    public JsonElement GetSkills() => tools.GetSkills();

    [McpServerTool(Name = "get_education", Title = "Jorge's education", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Gets the education of Jorge Collado Fuertes (degrees, including his Master's in Artificial Intelligence), " +
        "his spoken languages and certifications.")]
    public JsonElement GetEducation() => tools.GetEducation();

    [McpServerTool(Name = "get_projects", Title = "Jorge's projects", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Gets the personal projects of Jorge Collado Fuertes, with descriptions and links.")]
    public JsonElement GetProjects() => tools.GetProjects();

    [McpServerTool(Name = "get_contact", Title = "How to contact Jorge", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [Description("Gets the public ways to contact Jorge Collado Fuertes, such as his LinkedIn profile.")]
    public JsonElement GetContact() => tools.GetContact();
}
