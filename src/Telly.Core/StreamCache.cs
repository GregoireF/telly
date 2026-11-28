namespace Telly;

/// <summary>
/// Addresses resolved ahead of time, so zapping does not wait for a broadcaster's API (France TV, TF1, Dailymotion,
/// Arte): once a channel plays, its neighbours in the category are resolved in the background and kept for a short
/// while, since the addresses carry tokens that expire. Only first tries use the cache: a retry after a failure always
/// asks for a fresh address.
/// </summary>
public sealed class StreamCache(TimeSpan lifetime, Func<DateTime>? clock = null) : IDisposable
{
    readonly Func<DateTime> _now = clock ?? (() => DateTime.UtcNow);
    readonly Dictionary<string, (Resolver.StreamSource Source, DateTime At)> _items = [];
    readonly SemaphoreSlim _ahead = new(2); // at most two resolutions ahead at a time, never in the way of the live one
    readonly object _gate = new();

    /// <summary>The address to play: from the cache when fresh and this is a first try, else from the broadcaster.</summary>
    public async Task<(Resolver.StreamSource Source, bool Cached)> GetAsync(Channel c, int failures, CancellationToken ct = default)
    {
        if (failures == 0 && TryGet(c.Id) is { } ready) return (ready, true);
        var source = await Resolver.ResolveAsync(c, failures, ct);
        if (failures == 0 && Worth(c)) Put(c.Id, source);
        return (source, false);
    }

    /// <summary>Resolves, in the background, the channels whose address is not fresh yet. Failures are left for playback.</summary>
    public void Prefetch(IEnumerable<Channel> channels)
    {
        foreach (var c in channels.Where(c => Worth(c) && TryGet(c.Id) is null))
        {
            _ = Task.Run(async () =>
            {
                await _ahead.WaitAsync();
                try { Put(c.Id, await Resolver.ResolveAsync(c)); }
                catch (Exception ex) when (Expected.Any(ex) || ex is ResolveException) { }
                finally { _ahead.Release(); }
            });
        }
    }

    /// <summary>Forgets an address that did not play (it will be asked again).</summary>
    public void Forget(string channelId) { lock (_gate) _items.Remove(channelId); }

    /// <summary>The channels before and after <paramref name="current"/> in its row, wrapping round: where ◀ ▶ go next.</summary>
    public static IEnumerable<Channel> Neighbours(IReadOnlyList<Channel> row, Channel current)
    {
        var i = row.ToList().FindIndex(c => c.Id == current.Id);
        if (i < 0 || row.Count < 2) yield break;
        yield return row[(i + 1) % row.Count];
        if (row.Count > 2) yield return row[(i - 1 + row.Count) % row.Count];
    }

    public void Dispose() => _ahead.Dispose();

    /// <summary>Only addresses that cost an API call are worth keeping: direct streams are already known.</summary>
    static bool Worth(Channel c) => c.Type is not ("hls" or "audio" or "page");

    Resolver.StreamSource? TryGet(string id)
    {
        lock (_gate)
            return _items.TryGetValue(id, out var e) && _now() - e.At < lifetime ? e.Source : null;
    }

    void Put(string id, Resolver.StreamSource source) { lock (_gate) _items[id] = (source, _now()); }
}
