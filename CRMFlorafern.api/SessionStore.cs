using System;
using System.Collections.Generic;
using System.Text;
using System.Collections.Concurrent;

namespace CRMFlorafern.api;

public static class SessionStore
{
    private static readonly ConcurrentDictionary<string, int> _sessions = new();

    public static string Create(int userId)
    {
        var token = Guid.NewGuid().ToString("N");
        _sessions[token] = userId;
        return token;
    }

    public static bool TryGet(string token, out int userId) =>
        _sessions.TryGetValue(token, out userId);

    public static void Remove(string token) => _sessions.TryRemove(token, out _);
}