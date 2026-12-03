using System.Text;

namespace PreguntAIme.Core;

/// <summary>
/// Feeds a streaming (Server-Sent Events) chat-completion response, byte by byte as it arrives,
/// into <see cref="GeminiThoughtSignatures"/>. Lines may be split across reads; only complete
/// <c>data:</c> lines that mention a thought signature are parsed.
/// </summary>
public sealed class GeminiSseSignatureScanner(GeminiThoughtSignatures signatures)
{
    private readonly MemoryStream _line = new();

    public void Append(ReadOnlySpan<byte> data)
    {
        while (!data.IsEmpty)
        {
            var newline = data.IndexOf((byte)'\n');
            if (newline < 0)
            {
                _line.Write(data);
                return;
            }

            _line.Write(data[..newline]);
            ProcessLine(Encoding.UTF8.GetString(_line.GetBuffer(), 0, (int)_line.Length).TrimEnd('\r'));
            _line.SetLength(0);
            data = data[(newline + 1)..];
        }
    }

    private void ProcessLine(string line)
    {
        if (line.StartsWith("data:", StringComparison.Ordinal) && line.Contains("thought_signature", StringComparison.Ordinal))
        {
            signatures.Capture(line["data:".Length..].Trim());
        }
    }
}
