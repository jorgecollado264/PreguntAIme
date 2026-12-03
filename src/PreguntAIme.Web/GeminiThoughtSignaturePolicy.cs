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
        if (message.Response is not { IsError: false } response)
        {
            return;
        }

        if (message.BufferResponse)
        {
            signatures.Capture(response.Content.ToString());
        }
        else if (response.ContentStream is { } stream)
        {
            // Streaming: scan SSE chunks as the SDK reads them, without delaying the stream.
            response.ContentStream = new ScanningReadStream(stream, new GeminiSseSignatureScanner(signatures));
        }
    }

    /// <summary>Read-only pass-through stream that shows every byte read to a scanner.</summary>
    private sealed class ScanningReadStream(Stream inner, GeminiSseSignatureScanner scanner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var read = inner.Read(buffer);
            scanner.Append(buffer[..read]);
            return read;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            scanner.Append(buffer.Span[..read]);
            return read;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
