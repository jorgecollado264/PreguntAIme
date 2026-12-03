using System.Text;
using System.Text.Json.Nodes;
using PreguntAIme.Core;

namespace PreguntAIme.Tests;

public class GeminiThoughtSignaturesTests
{
    private const string Response = """
        {
          "choices": [{
            "message": {
              "role": "assistant",
              "tool_calls": [{
                "id": "call_1",
                "type": "function",
                "function": { "name": "GetSkills", "arguments": "{}" },
                "extra_content": { "google": { "thought_signature": "sig-abc" } }
              }]
            }
          }]
        }
        """;

    private const string FollowUpRequest = """
        {
          "model": "gemini",
          "messages": [
            { "role": "user", "content": "skills?" },
            { "role": "assistant", "tool_calls": [{ "id": "call_1", "type": "function", "function": { "name": "GetSkills", "arguments": "{}" } }] },
            { "role": "tool", "tool_call_id": "call_1", "content": "[\"C#\"]" }
          ]
        }
        """;

    [Fact]
    public void Inject_adds_captured_signature_to_matching_tool_call()
    {
        var signatures = new GeminiThoughtSignatures();
        signatures.Capture(Response);

        var request = JsonNode.Parse(signatures.Inject(FollowUpRequest))!;

        Assert.Equal(
            "sig-abc",
            request["messages"]![1]!["tool_calls"]![0]!["extra_content"]!["google"]!["thought_signature"]!.GetValue<string>());
    }

    [Fact]
    public void Inject_returns_same_instance_when_nothing_matches()
    {
        var signatures = new GeminiThoughtSignatures();
        signatures.Capture(Response.Replace("call_1", "call_other"));

        Assert.Same(FollowUpRequest, signatures.Inject(FollowUpRequest));
    }

    [Fact]
    public void Capture_ignores_non_json_and_responses_without_tool_calls()
    {
        var signatures = new GeminiThoughtSignatures();

        signatures.Capture("not json");
        signatures.Capture("""{ "choices": [{ "message": { "role": "assistant", "content": "hi" } }] }""");

        Assert.Equal(0, signatures.Count);
    }

    [Fact]
    public void Capture_prunes_entries_older_than_retention()
    {
        var time = new ManualTimeProvider();
        var signatures = new GeminiThoughtSignatures(time, TimeSpan.FromMinutes(10));
        signatures.Capture(Response);

        time.Advance(TimeSpan.FromMinutes(11));
        signatures.Capture(Response.Replace("call_1", "call_2"));

        Assert.Equal(1, signatures.Count);
        Assert.Same(FollowUpRequest, signatures.Inject(FollowUpRequest));
    }

    [Fact]
    public void Scanner_captures_signature_from_sse_chunk_split_across_reads()
    {
        var signatures = new GeminiThoughtSignatures();
        var scanner = new GeminiSseSignatureScanner(signatures);
        var sse = Encoding.UTF8.GetBytes(
            """data: {"choices":[{"delta":{"tool_calls":[{"id":"call_1","type":"function","function":{"name":"GetSkills","arguments":"{}"},"extra_content":{"google":{"thought_signature":"sig-abc"}}}]},"index":0}]}"""
            + "\r\n\r\ndata: [DONE]\n\n");

        // Feed in small pieces, as a network stream would.
        for (var i = 0; i < sse.Length; i += 7)
        {
            scanner.Append(sse.AsSpan(i, Math.Min(7, sse.Length - i)));
        }

        Assert.Equal(1, signatures.Count);
        Assert.Contains("sig-abc", signatures.Inject(FollowUpRequest));
    }
}
