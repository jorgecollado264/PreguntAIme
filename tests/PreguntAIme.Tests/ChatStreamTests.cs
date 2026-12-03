using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net.ServerSentEvents;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using PreguntAIme.Web;

namespace PreguntAIme.Tests;

public class ChatStreamTests
{
    private static readonly ChatMessage[] Turn = [new(ChatRole.User, "hi")];

    [Fact]
    public async Task Streams_text_fragments_as_message_events()
    {
        var events = await Run(new FakeChatClient(["Jorge ", "works at ", "GVECI."]));

        Assert.All(events, e => Assert.Equal(ChatStream.MessageEvent, e.EventType));
        Assert.Equal("Jorge works at GVECI.", string.Concat(events.Select(e => e.Data)));
    }

    [Fact]
    public async Task Model_failure_mid_stream_ends_with_friendly_error_event()
    {
        var quota = new ClientResultException("quota", new FakeResponse(429));

        var events = await Run(new FakeChatClient(["Partial "], quota));

        Assert.Equal(["Partial ", ChatStream.FriendlyError], events.Select(e => e.Data));
        Assert.Equal(ChatStream.ErrorEvent, events[^1].EventType);
    }

    [Fact]
    public async Task Unexpected_error_also_ends_with_friendly_error_event()
    {
        var events = await Run(new FakeChatClient(error: new InvalidOperationException("boom")));

        Assert.Equal(ChatStream.FriendlyError, Assert.Single(events).Data);
    }

    private static async Task<List<SseItem<string>>> Run(IChatClient client)
    {
        AIAgent agent = new ChatClientAgent(client);
        var session = await agent.CreateSessionAsync();
        var events = new List<SseItem<string>>();
        await foreach (var e in ChatStream.RunAsync(agent, session, Turn, NullLogger.Instance))
        {
            events.Add(e);
        }

        return events;
    }

    private sealed class FakeResponse(int status) : PipelineResponse
    {
        public override int Status => status;
        public override string ReasonPhrase => "Too Many Requests";
        public override Stream? ContentStream { get; set; }
        public override BinaryData Content => BinaryData.Empty;
        protected override PipelineResponseHeaders HeadersCore => throw new NotSupportedException();
        public override BinaryData BufferContent(CancellationToken cancellationToken = default) => BinaryData.Empty;
        public override ValueTask<BinaryData> BufferContentAsync(CancellationToken cancellationToken = default) => new(BinaryData.Empty);
        public override void Dispose() { }
    }
}
