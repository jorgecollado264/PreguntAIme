using System.ClientModel;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace PreguntAIme.Web;

/// <summary>
/// Turns an agent streaming run into Server-Sent Events: one "message" event per text fragment.
/// A model failure (quota 429 or any other error) never breaks the stream: it is logged and
/// reported to the visitor as a final, friendly "error" event.
/// </summary>
public static class ChatStream
{
    public const string MessageEvent = "message";
    public const string ErrorEvent = "error";
    public const string FriendlyError = "I'm getting a lot of questions right now, please try again in a minute";

    public static async IAsyncEnumerable<SseItem<string>> RunAsync(
        AIAgent agent,
        AgentSession session,
        IEnumerable<ChatMessage> messages,
        ILogger logger,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        await using var updates = agent.RunStreamingAsync(messages, session, cancellationToken: ct).GetAsyncEnumerator(ct);

        while (true)
        {
            // C# does not allow yield inside a try with a catch, so advance the enumerator here
            // and yield outside.
            string? text;
            var failed = false;
            try
            {
                if (!await updates.MoveNextAsync())
                {
                    break;
                }

                text = updates.Current.Text;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break; // The visitor closed the connection.
            }
            catch (ClientResultException ex) when (ex.Status == StatusCodes.Status429TooManyRequests)
            {
                logger.LogWarning(ex, "Gemini quota exhausted (429).");
                text = null;
                failed = true;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "The model failed while streaming a chat response.");
                text = null;
                failed = true;
            }

            if (failed)
            {
                yield return new SseItem<string>(FriendlyError, ErrorEvent);
                break;
            }

            if (!string.IsNullOrEmpty(text))
            {
                yield return new SseItem<string>(text, MessageEvent);
            }
        }
    }
}
