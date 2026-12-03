using System.Collections.Concurrent;
using Microsoft.Agents.AI;

namespace PreguntAIme.Web;

/// <summary>
/// In-memory agent sessions (conversation memory) by visitor session id.
/// Sessions expire after <see cref="IdleTimeout"/> without use; at most <see cref="MaxSessions"/> are kept,
/// evicting the least recently used. v1: a single instance, lost on restart, no per-session locking.
/// </summary>
public sealed class SessionStore(TimeProvider time)
{
    public const int MaxSessions = 1_000;
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(30);

    private readonly ConcurrentDictionary<string, Entry> _sessions = new();

    public int Count => _sessions.Count;

    public async ValueTask<AgentSession> GetOrCreateAsync(string sessionId, AIAgent agent, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        if (_sessions.TryGetValue(sessionId, out var existing) && !existing.IsExpired(now))
        {
            existing.LastUsed = now;
            return existing.Session;
        }

        var session = await agent.CreateSessionAsync(ct);
        _sessions[sessionId] = new Entry(session) { LastUsed = now };
        Evict(now);
        return session;
    }

    private void Evict(DateTimeOffset now)
    {
        foreach (var (id, entry) in _sessions)
        {
            if (entry.IsExpired(now))
            {
                _sessions.TryRemove(id, out _);
            }
        }

        var overflow = _sessions.Count - MaxSessions;
        if (overflow > 0)
        {
            foreach (var (id, _) in _sessions.OrderBy(p => p.Value.LastUsed).Take(overflow).ToList())
            {
                _sessions.TryRemove(id, out _);
            }
        }
    }

    private sealed class Entry(AgentSession session)
    {
        public AgentSession Session { get; } = session;

        public DateTimeOffset LastUsed { get; set; }

        public bool IsExpired(DateTimeOffset now) => now - LastUsed > IdleTimeout;
    }
}
