using Microsoft.Agents.AI;
using PreguntAIme.Web;

namespace PreguntAIme.Tests;

public class SessionStoreTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly AIAgent _agent = new ChatClientAgent(new FakeChatClient());

    [Fact]
    public async Task Same_id_returns_same_session()
    {
        var store = new SessionStore(_time);

        var first = await store.GetOrCreateAsync("a", _agent, CancellationToken.None);
        var second = await store.GetOrCreateAsync("a", _agent, CancellationToken.None);

        Assert.Same(first, second);
    }

    [Fact]
    public async Task Different_ids_return_different_sessions()
    {
        var store = new SessionStore(_time);

        var a = await store.GetOrCreateAsync("a", _agent, CancellationToken.None);
        var b = await store.GetOrCreateAsync("b", _agent, CancellationToken.None);

        Assert.NotSame(a, b);
    }

    [Fact]
    public async Task Use_keeps_session_alive_and_idle_timeout_expires_it()
    {
        var store = new SessionStore(_time);
        var original = await store.GetOrCreateAsync("a", _agent, CancellationToken.None);

        _time.Advance(TimeSpan.FromMinutes(20));
        Assert.Same(original, await store.GetOrCreateAsync("a", _agent, CancellationToken.None));

        _time.Advance(TimeSpan.FromMinutes(20)); // 20 min idle since last use: still alive
        Assert.Same(original, await store.GetOrCreateAsync("a", _agent, CancellationToken.None));

        _time.Advance(SessionStore.IdleTimeout + TimeSpan.FromSeconds(1));
        Assert.NotSame(original, await store.GetOrCreateAsync("a", _agent, CancellationToken.None));
    }

    [Fact]
    public async Task Over_the_limit_evicts_the_least_recently_used()
    {
        var store = new SessionStore(_time);
        var oldest = await store.GetOrCreateAsync("oldest", _agent, CancellationToken.None);
        for (var i = 0; i < SessionStore.MaxSessions; i++)
        {
            _time.Advance(TimeSpan.FromMilliseconds(1));
            await store.GetOrCreateAsync($"s{i}", _agent, CancellationToken.None);
        }

        Assert.Equal(SessionStore.MaxSessions, store.Count);
        Assert.NotSame(oldest, await store.GetOrCreateAsync("oldest", _agent, CancellationToken.None));
    }
}
