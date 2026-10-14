using System.Collections.Concurrent;

namespace EventPhotoFinder.Services.Chat;

public sealed class ChatPresence(TimeProvider clock)
{
    private sealed record Session(string UserKey, DateTimeOffset Expires);
    private readonly ConcurrentDictionary<string, Session> admins = new();
    public void Connect(string connectionId, string userKey) => admins[connectionId] = new(userKey, DateTimeOffset.MaxValue);
    public void Disconnect(string connectionId)
    {
        // Allow normal navigation between pages without briefly reporting offline.
        if (admins.TryGetValue(connectionId, out var session))
            admins[connectionId] = session with { Expires = clock.GetUtcNow().AddSeconds(20) };
    }
    public bool AnyOnline(IEnumerable<string> validUserKeys)
    {
        var now = clock.GetUtcNow();
        foreach (var entry in admins)
            if (entry.Value.Expires <= now) admins.TryRemove(entry.Key, out _);
        var allowed = validUserKeys.ToHashSet(StringComparer.Ordinal);
        return admins.Values.Any(x => x.Expires > now && allowed.Contains(x.UserKey));
    }
}
