namespace PreguntAIme.Core;

/// <summary>A chat message from the website visitor.</summary>
public sealed record ChatRequest(string SessionId, string Message)
{
    public const int MaxMessageLength = 500;
    public const int MaxSessionIdLength = 100;

    /// <summary>Returns validation errors by field (empty when valid), shaped for a ValidationProblem response.</summary>
    public Dictionary<string, string[]> Validate()
    {
        // JSON binding can still produce nulls despite the non-nullable declarations.
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(SessionId))
        {
            errors[nameof(SessionId)] = ["SessionId is required."];
        }
        else if (SessionId.Length > MaxSessionIdLength)
        {
            errors[nameof(SessionId)] = [$"SessionId must be at most {MaxSessionIdLength} characters."];
        }

        if (string.IsNullOrWhiteSpace(Message) || Message.Length > MaxMessageLength)
        {
            errors[nameof(Message)] = [$"Message must be between 1 and {MaxMessageLength} characters."];
        }

        return errors;
    }
}
