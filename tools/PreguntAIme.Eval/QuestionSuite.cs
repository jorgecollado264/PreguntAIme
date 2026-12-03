using System.Text.Json;
using System.Text.Json.Serialization;

namespace PreguntAIme.Eval;

/// <summary>tests/eval/questions.json: single questions, or multi-turn cases with "turns".</summary>
public sealed record QuestionSuite(IReadOnlyList<EvalCase> Questions)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static QuestionSuite Load(string path)
    {
        var suite = JsonSerializer.Deserialize<QuestionSuite>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException($"{path} is empty.");

        var duplicate = suite.Questions.GroupBy(q => q.Id).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidDataException($"Duplicate question id '{duplicate.Key}' in {path}.");
        }

        foreach (var q in suite.Questions.Where(q => q.Turns.Count == 0))
        {
            throw new InvalidDataException($"Question '{q.Id}' needs a 'question' or 'turns'.");
        }

        return suite;
    }
}

public sealed record EvalCase(
    string Id,
    string Category,
    string? Question,
    string? Expect,
    [property: JsonPropertyName("turns")] IReadOnlyList<Turn>? TurnList)
{
    /// <summary>The messages to send: the single question, or every turn of a conversation.</summary>
    [JsonIgnore]
    public IReadOnlyList<Turn> Turns =>
        TurnList is { Count: > 0 } ? TurnList
        : Question is { } q ? [new Turn(q, Expect ?? "")]
        : [];
}

public sealed record Turn(string Question, string Expect);
