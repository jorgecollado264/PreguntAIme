using System.Text.Json;
using System.Text.Json.Nodes;

namespace PreguntAIme.Core;

/// <summary>
/// Read-only access to the career profile (profile.json), section by section.
/// </summary>
public sealed class ProfileStore(JsonObject root)
{
    private static readonly JsonNodeOptions NodeOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static ProfileStore Load(string path) => Parse(File.ReadAllText(path));

    public static ProfileStore Parse(string json) =>
        new(JsonNode.Parse(json, NodeOptions) as JsonObject
            ?? throw new InvalidDataException("The profile JSON must be an object."));

    public IEnumerable<string> SectionNames => root.Select(p => p.Key);

    /// <summary>
    /// Returns the given top-level section as indented JSON, or a message if it does not exist.
    /// </summary>
    public string Section(string name) =>
        root.TryGetPropertyValue(name, out var node)
            ? node?.ToJsonString(Indented) ?? "null"
            : $"Section '{name}' not found. Available sections: {string.Join(", ", SectionNames)}.";
}
