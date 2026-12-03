using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PreguntAIme.Core;

/// <summary>
/// Read-only access to the career profile (profile.json), section by section.
/// </summary>
public sealed class ProfileStore(JsonObject root)
{
    private static readonly JsonNodeOptions NodeOptions = new() { PropertyNameCaseInsensitive = true };

    // Relaxed escaping keeps accents readable ("Inglés", not "Inglés") for the model and saves tokens.
    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static ProfileStore Load(string path) => Parse(File.ReadAllText(path));

    public static ProfileStore Parse(string json) =>
        new(JsonNode.Parse(json, NodeOptions) as JsonObject
            ?? throw new InvalidDataException("The profile JSON must be an object."));

    public IEnumerable<string> SectionNames => root.Select(p => p.Key);

    /// <summary>The whole profile as compact JSON (for the website), serialized once.</summary>
    public string ToJson() => _json ??= root.ToJsonString(Compact);

    private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private string? _json;

    /// <summary>
    /// Returns the given top-level section as indented JSON, or a message if it does not exist.
    /// </summary>
    public string Section(string name) =>
        root.TryGetPropertyValue(name, out var node)
            ? node?.ToJsonString(Indented) ?? "null"
            : NotFound(name);

    /// <summary>
    /// Like <see cref="Section(string)"/>, but lets the caller enrich a copy of the section first
    /// (the stored profile is never modified).
    /// </summary>
    public string Section(string name, Action<JsonNode> transform)
    {
        if (!root.TryGetPropertyValue(name, out var node) || node is null)
        {
            return Section(name);
        }

        var copy = node.DeepClone();
        transform(copy);
        return copy.ToJsonString(Indented);
    }

    /// <summary>
    /// Returns several top-level sections as one indented JSON object, skipping any that do not exist.
    /// </summary>
    public string Sections(params string[] names)
    {
        var result = new JsonObject();
        foreach (var name in names)
        {
            if (root.TryGetPropertyValue(name, out var node))
            {
                result[name] = node?.DeepClone();
            }
        }

        return result.Count > 0 ? result.ToJsonString(Indented) : NotFound(string.Join(", ", names));
    }

    private string NotFound(string name) =>
        $"Section '{name}' not found. Available sections: {string.Join(", ", SectionNames)}.";
}
