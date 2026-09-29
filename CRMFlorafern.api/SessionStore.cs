using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;

namespace CRMFlorafern.api;

/// <summary>
/// Signed-in sessions: token -> user, kept in memory (they end when the API restarts).
/// A token that has not been used for IdleTimeout ends; so do all of a user's tokens when their
/// password changes or their account is deactivated (RemoveAllForUser).
/// </summary>
public static class SessionStore
{
    /// <summary>A session ends after this long without a request.</summary>
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(8);

    private sealed class Session
    {
        public Session(int userId) => UserId = userId;

        public int UserId { get; }

        /// <summary>DateTime.UtcNow.Ticks of the last request (Interlocked, several requests can race).</summary>
        public long LastSeenUtcTicks;

        public DateTime LastSeenUtc => new(Interlocked.Read(ref LastSeenUtcTicks), DateTimeKind.Utc);

        public bool IsExpired(DateTime nowUtc) => nowUtc - LastSeenUtc > IdleTimeout;
    }

    private static readonly ConcurrentDictionary<string, Session> _sessions = new();

    public static string Create(int userId)
    {
        RemoveExpired();

        var token = Guid.NewGuid().ToString("N");
        _sessions[token] = new Session(userId) { LastSeenUtcTicks = DateTime.UtcNow.Ticks };
        return token;
    }

    /// <summary>False (and the token is removed) when it is unknown or has been idle too long.</summary>
    public static bool TryGet(string token, out int userId)
    {
        userId = 0;

        if (!_sessions.TryGetValue(token, out var session))
            return false;

        DateTime now = DateTime.UtcNow;

        if (session.IsExpired(now))
        {
            _sessions.TryRemove(token, out _);
            return false;
        }

        Interlocked.Exchange(ref session.LastSeenUtcTicks, now.Ticks);
        userId = session.UserId;
        return true;
    }

    public static void Remove(string token) => _sessions.TryRemove(token, out _);

    /// <summary>Ends every session of the user, except keepToken (the caller's own, when given).</summary>
    public static void RemoveAllForUser(int userId, string? keepToken = null)
    {
        foreach (var (token, session) in _sessions)
        {
            if (session.UserId == userId && token != keepToken)
                _sessions.TryRemove(token, out _);
        }
    }

    /// <summary>Drops idle tokens that were never used again (otherwise they would stay in memory).</summary>
    private static void RemoveExpired()
    {
        DateTime now = DateTime.UtcNow;

        foreach (var token in _sessions.Where(s => s.Value.IsExpired(now)).Select(s => s.Key).ToList())
            _sessions.TryRemove(token, out _);
    }
}
