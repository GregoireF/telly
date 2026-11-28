using System.Globalization;

namespace Telly;

/// <summary>What typed digits lead to: the exact channel, the longer numbers still possible, and how long to wait.</summary>
public sealed record NumberMatch(Channel? Exact, IReadOnlyList<Channel> Longer, TimeSpan Wait);

/// <summary>
/// Number entry on the remote: "1" may become 13 … 18, so Telly waits longer while another digit could
/// follow, and opens the channel quickly when no longer number exists.
/// </summary>
public static class NumberEntry
{
    /// <summary>Wait when no longer number is possible.</summary>
    public static readonly TimeSpan QuickWait = TimeSpan.FromMilliseconds(900);
    /// <summary>Wait when another digit could follow.</summary>
    public static readonly TimeSpan LongWait = TimeSpan.FromMilliseconds(1800);

    public static NumberMatch Match(IEnumerable<Channel> channels, string digits)
    {
        ArgumentNullException.ThrowIfNull(channels);
        var list = channels as IReadOnlyCollection<Channel> ?? channels.ToList();
        var n = int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : -1;
        var exact = list.FirstOrDefault(c => c.Number == n);
        var longer = list
            .Where(c => c.Number != n && c.Number.ToString(CultureInfo.InvariantCulture).StartsWith(digits, StringComparison.Ordinal))
            .OrderBy(c => c.Number)
            .ToList();
        return new(exact, longer, longer.Count == 0 ? QuickWait : LongWait);
    }

    /// <summary>The channel the digits open (when OK is pressed or the wait ends), if any.</summary>
    public static Channel? Resolve(IEnumerable<Channel> channels, string digits) =>
        int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? channels.FirstOrDefault(c => c.Number == n) : null;
}
