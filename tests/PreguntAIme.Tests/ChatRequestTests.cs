using PreguntAIme.Core;

namespace PreguntAIme.Tests;

public class ChatRequestTests
{
    [Fact]
    public void Valid_request_has_no_errors() =>
        Assert.Empty(new ChatRequest("abc", "Where does Jorge work?").Validate());

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Empty_session_id_is_invalid(string? sessionId) =>
        Assert.Contains(nameof(ChatRequest.SessionId), new ChatRequest(sessionId!, "hi").Validate().Keys);

    [Fact]
    public void Too_long_session_id_is_invalid() =>
        Assert.Contains(
            nameof(ChatRequest.SessionId),
            new ChatRequest(new string('x', ChatRequest.MaxSessionIdLength + 1), "hi").Validate().Keys);

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Empty_message_is_invalid(string? message) =>
        Assert.Contains(nameof(ChatRequest.Message), new ChatRequest("abc", message!).Validate().Keys);

    [Fact]
    public void Message_length_limit_is_inclusive()
    {
        Assert.Empty(new ChatRequest("abc", new string('a', ChatRequest.MaxMessageLength)).Validate());
        Assert.Contains(
            nameof(ChatRequest.Message),
            new ChatRequest("abc", new string('a', ChatRequest.MaxMessageLength + 1)).Validate().Keys);
    }
}
