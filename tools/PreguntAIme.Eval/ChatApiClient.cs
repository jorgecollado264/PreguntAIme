using System.Net;
using System.Net.Http.Json;
using System.Net.ServerSentEvents;
using System.Text;

namespace PreguntAIme.Eval;

/// <summary>Calls the website's POST /api/chat and joins the streamed text fragments.</summary>
public sealed class ChatApiClient(HttpClient http)
{
    public async Task<bool> IsUpAsync()
    {
        try
        {
            using var response = await http.GetAsync("/");
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    public async Task<ChatAnswer> AskAsync(string sessionId, string message)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/chat")
            {
                Content = JsonContent.Create(new { sessionId, message }),
            };
            request.Headers.Accept.ParseAdd("text/event-stream");

            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return ChatAnswer.Failure("", "HTTP 429 from the website's rate limiter");
            }

            if (!response.IsSuccessStatusCode)
            {
                return ChatAnswer.Failure("", $"HTTP {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
            }

            var text = new StringBuilder();
            await using var stream = await response.Content.ReadAsStreamAsync();
            await foreach (var item in SseParser.Create(stream).EnumerateAsync())
            {
                if (item.EventType == "error")
                {
                    // The server ends the stream with a friendly message when the model fails (e.g. quota).
                    return ChatAnswer.Failure(text.ToString(), $"error event: {item.Data}");
                }

                text.Append(item.Data);
            }

            return text.Length > 0 ? new ChatAnswer(text.ToString(), null) : ChatAnswer.Failure("", "empty answer");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            return ChatAnswer.Failure("", ex.Message);
        }
    }
}

public sealed record ChatAnswer(string Text, string? Error)
{
    public bool Failed => Error is not null;

    public static ChatAnswer Failure(string partialText, string error) => new(partialText, error);
}
