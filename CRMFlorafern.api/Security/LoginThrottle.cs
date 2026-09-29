using System.Collections.Concurrent;

namespace CRMFlorafern.api.Security;

/// <summary>
/// Limits password guessing: after MaxFailures wrong passwords for a username within Window, that
/// username is locked for LockDuration, even for the right password. Kept in memory (a restart clears
/// it) and shared by sign-in and the discount-approval dialog, so both count toward the same limit.
///
///   if (LoginThrottle.IsLocked(username, out var wait)) return ...LockedMessage(wait)...;
///   if (wrong password) { if (LoginThrottle.RecordFailure(username)) log "locked"; ... }
///   else LoginThrottle.Reset(username);
/// </summary>
public static class LoginThrottle
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    private sealed class Entry
    {
        public readonly Queue<DateTime> Failures = new();
        public DateTime? LockedUntilUtc;
    }

    private static readonly ConcurrentDictionary<string, Entry> _entries = new();

    private static string Key(string username) => username.Trim().ToLowerInvariant();

    /// <summary>True while the username is locked; wait = time left.</summary>
    public static bool IsLocked(string username, out TimeSpan wait)
    {
        wait = TimeSpan.Zero;

        if (!_entries.TryGetValue(Key(username), out var entry))
            return false;

        lock (entry)
        {
            DateTime now = DateTime.UtcNow;

            if (entry.LockedUntilUtc is DateTime until && until > now)
            {
                wait = until - now;
                return true;
            }

            return false;
        }
    }

    /// <summary>Counts a wrong password. Returns true when this failure locks the username.</summary>
    public static bool RecordFailure(string username)
    {
        SweepIfLarge();

        var entry = _entries.GetOrAdd(Key(username), _ => new Entry());

        lock (entry)
        {
            DateTime now = DateTime.UtcNow;

            if (entry.LockedUntilUtc is DateTime until && until > now)
                return false;   // already locked

            // Sliding window: only failures in the last 15 minutes count.
            while (entry.Failures.Count > 0 && now - entry.Failures.Peek() > Window)
                entry.Failures.Dequeue();

            entry.Failures.Enqueue(now);

            if (entry.Failures.Count < MaxFailures)
                return false;

            entry.Failures.Clear();
            entry.LockedUntilUtc = now + LockDuration;
            return true;
        }
    }

    /// <summary>The right password was given: forget earlier failures.</summary>
    public static void Reset(string username) => _entries.TryRemove(Key(username), out _);

    /// <summary>"Too many failed attempts. Try again in 12 minutes."</summary>
    public static string LockedMessage(TimeSpan wait)
    {
        int minutes = Math.Max(1, (int)Math.Ceiling(wait.TotalMinutes));
        return $"Too many failed attempts. Try again in {minutes} minute{(minutes == 1 ? "" : "s")}.";
    }

    /// <summary>
    /// Wrong usernames are counted too, so the table could grow; drop entries with no recent failure
    /// and no active lock once it gets large.
    /// </summary>
    private static void SweepIfLarge()
    {
        if (_entries.Count < 1000)
            return;

        DateTime now = DateTime.UtcNow;

        foreach (var (key, entry) in _entries)
        {
            lock (entry)
            {
                bool locked = entry.LockedUntilUtc is DateTime until && until > now;
                bool recent = entry.Failures.Count > 0 && now - entry.Failures.Last() <= Window;

                if (!locked && !recent)
                    _entries.TryRemove(key, out _);
            }
        }
    }
}
