using System.ClientModel;
using System.ClientModel.Primitives;
using PreguntAIme.Core;

namespace PreguntAIme.Web;

/// <summary>
/// OpenAI client pipeline policy that keeps Gemini thought signatures on tool calls
/// (see <see cref="GeminiThoughtSignatures"/>). Only buffered (non-streaming) responses are captured.
/// </summary>
internal sealed class GeminiThoughtSignaturePolicy(GeminiThoughtSignatures signatures) : PipelinePolicy
{
    public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        InjectIntoRequest(message);
        ProcessNext(message, pipeline, currentIndex);
        CaptureFromResponse(message);
    }

    public override async ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        InjectIntoRequest(message);
        await ProcessNextAsync(message, pipeline, currentIndex).ConfigureAwait(false);
        CaptureFromResponse(message);
    }

    private void InjectIntoRequest(PipelineMessage message)
    {
        if (message.Request.Content is not { } content)
        {
            return;
        }

        using var buffer = new MemoryStream();
        content.WriteTo(buffer);
        var json = System.Text.Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);

        var updated = signatures.Inject(json);
        if (!ReferenceEquals(updated, json))
        {
            message.Request.Content = BinaryContent.Create(BinaryData.FromString(updated));
        }
    }

    private void CaptureFromResponse(PipelineMessage message)
    {
        if (message.BufferResponse && message.Response is { IsError: false } response)
        {
            signatures.Capture(response.Content.ToString());
        }
    }
}
