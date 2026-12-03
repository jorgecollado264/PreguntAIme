using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace PreguntAIme.Tests;

/// <summary>Chat client stub: streams the given fragments, or throws, without calling any model.</summary>
internal sealed class FakeChatClient(IEnumerable<string>? fragments = null, Exception? error = null) : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        error is null
            ? Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, string.Concat(fragments ?? []))))
            : Task.FromException<ChatResponse>(error);

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var fragment in fragments ?? [])
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, fragment);
        }

        if (error is not null)
        {
            throw error;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
