using System.Collections.Concurrent;
using System.Text.Json.Nodes;

namespace PreguntAIme.Core;

/// <summary>
/// Round-trips Gemini 3 "thought signatures" through its OpenAI-compatible endpoint.
/// Gemini returns each tool call with <c>extra_content.google.thought_signature</c> and rejects (HTTP 400)
/// the next request if that tool call comes back without it. The OpenAI .NET SDK drops unknown fields,
/// so we capture them from chat-completion responses and re-inject them, by tool call id, into requests.
/// See https://ai.google.dev/gemini-api/docs/thought-signatures.
/// </summary>
public sealed class GeminiThoughtSignatures(TimeProvider time, TimeSpan? retention = null)
{
    private readonly TimeSpan _retention = retention ?? TimeSpan.FromHours(1);
    private readonly ConcurrentDictionary<string, (JsonNode ExtraContent, DateTimeOffset StoredAt)> _byToolCallId = new();

    public GeminiThoughtSignatures() : this(TimeProvider.System) { }

    public int Count => _byToolCallId.Count;

    /// <summary>
    /// Stores the <c>extra_content</c> of every tool call in a chat-completion response body
    /// (<c>choices[].message</c>) or streaming chunk (<c>choices[].delta</c>).
    /// </summary>
    public void Capture(string responseJson)
    {
        Prune();
        if (TryParse(responseJson)?["choices"] is not JsonArray choices)
        {
            return;
        }

        foreach (var toolCall in choices.SelectMany(c => ToolCalls(c?["message"]).Concat(ToolCalls(c?["delta"]))))
        {
            if (toolCall["id"]?.GetValue<string>() is { } id && toolCall["extra_content"] is { } extra)
            {
                _byToolCallId[id] = (extra.DeepClone(), time.GetUtcNow());
            }
        }
    }

    /// <summary>
    /// Adds the stored <c>extra_content</c> back to matching tool calls in a chat-completion request body.
    /// Returns the input unchanged when there is nothing to add.
    /// </summary>
    public string Inject(string requestJson)
    {
        if (_byToolCallId.IsEmpty || TryParse(requestJson)?["messages"] is not JsonArray messages)
        {
            return requestJson;
        }

        var changed = false;
        foreach (var toolCall in messages.SelectMany(ToolCalls))
        {
            if (toolCall["extra_content"] is null
                && toolCall["id"]?.GetValue<string>() is { } id
                && _byToolCallId.TryGetValue(id, out var stored))
            {
                toolCall["extra_content"] = stored.ExtraContent.DeepClone();
                changed = true;
            }
        }

        return changed ? messages.Root.ToJsonString() : requestJson;
    }

    private static IEnumerable<JsonObject> ToolCalls(JsonNode? message) =>
        message?["tool_calls"] is JsonArray calls ? calls.OfType<JsonObject>() : [];

    private static JsonNode? TryParse(string json)
    {
        try
        {
            return JsonNode.Parse(json);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private void Prune()
    {
        var cutoff = time.GetUtcNow() - _retention;
        foreach (var (id, entry) in _byToolCallId)
        {
            if (entry.StoredAt < cutoff)
            {
                _byToolCallId.TryRemove(id, out _);
            }
        }
    }
}
