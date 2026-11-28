using System.Globalization;
using System.Text;

namespace Telly;

/// <summary>
/// Finds a show in the TV guide from a few typed words (« foot », « meteo », « 13h15 dimanche »), without accents or
/// capitals mattering: every word must appear in the title or the subtitle. Shows on now come first, then the next
/// ones by start time, over the next two days. The index is the guide itself, kept in memory: nothing is sent anywhere.
/// </summary>
public static class GuideSearch
{
    public sealed record Hit(Channel Channel, Epg.Show Show, bool OnNow);

    static readonly TimeSpan Ahead = TimeSpan.FromHours(48);

    /// <summary>Searches the loaded guide (<see cref="Epg"/>).</summary>
    public static List<Hit> Find(string query, IEnumerable<Channel> channels, DateTimeOffset now, int max = 30)
    {
        var byGuideId = new Dictionary<string, Channel>();
        foreach (var c in channels.Where(c => c.Kind == "tv"))
            if (Epg.GuideId(c) is { } id) byGuideId.TryAdd(id, c);
        return Find(query, Epg.Shows.SelectMany(kv => byGuideId.TryGetValue(kv.Key, out var c) ? kv.Value.Select(s => (c, s)) : []), now, max);
    }

    internal static List<Hit> Find(string query, IEnumerable<(Channel Channel, Epg.Show Show)> shows, DateTimeOffset now, int max = 30)
    {
        var words = Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];
        return [.. shows
            .Where(x => x.Show.Stop > now && x.Show.Start < now + Ahead)
            .Where(x => Key(x.Show) is var text && words.All(text.Contains))
            .Select(x => new Hit(x.Channel, x.Show, x.Show.Start <= now))
            .OrderByDescending(h => h.OnNow).ThenBy(h => h.Show.Start).ThenBy(h => h.Channel.Number)
            .DistinctBy(h => (h.Channel.Id, Normalize(h.Show.Title))) // a series repeated on one channel: its next episode only
            .Take(max)];
    }

    // The index: each show's searchable text, worked out once and kept as long as the show is in the guide.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Epg.Show, string> Keys = [];

    static string Key(Epg.Show s) => Keys.GetValue(s, x => Normalize(x.Title + " " + x.SubTitle));

    /// <summary>Lower case, no accents, single spaces: « Météo-France » → « meteo france ».</summary>
    public static string Normalize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : ' ');
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
