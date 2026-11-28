using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Xml;

namespace Telly;

/// <summary>
/// The TV guide of the TNT channels, from xmltvfr.fr (free XMLTV, about 0.8 MB zipped): refreshed when older than
/// 12 hours and kept in the data folder, so it works offline. Gives the programme on now and the next one, and the
/// shows <see cref="GuideSearch"/> searches.
/// </summary>
public static class Epg
{
    public sealed record Show(string Title, string? SubTitle, DateTimeOffset Start, DateTimeOffset Stop)
    {
        public double Progress(DateTimeOffset now) => Math.Clamp((now - Start).TotalSeconds / Math.Max(1, (Stop - Start).TotalSeconds), 0, 1);
    }

    const string Url = "https://xmltvfr.fr/xmltv/xmltv_tnt.zip";
    static readonly HttpClient Http = Net.Client(TimeSpan.FromSeconds(40));
    static Dictionary<string, List<Show>> _guide = [];
    static string Dir => Path.Combine(Settings.Dir, "epg");
    static string ZipPath => Path.Combine(Dir, "xmltv_tnt.zip");

    // Telly ids → XMLTV ids where they differ (only matches we are sure of).
    static readonly Dictionary<string, string> Map = new()
    {
        ["france2"] = "France2.fr",
        ["france3"] = "France3.fr",
        ["france4"] = "France4.fr",
        ["france5"] = "France5.fr",
        ["arte"] = "Arte.fr",
        ["bfmtv"] = "BFMTV.fr",
        ["cnews"] = "CNews.fr",
        ["lci"] = "LCI.fr",
        ["franceinfo"] = "FranceInfo.fr",
        ["lequipe"] = "LEquipe21.fr",
        ["publicsenat"] = "LaChaineParlementaire.fr",
        ["T18.fr"] = "T18.fr",
        ["RMCDecouverte.fr@SD"] = "RMCDecouverte.fr",
        ["RMCStory.fr@SD"] = "Numero23.fr",
    };

    public static event Action? Updated;

    /// <summary>Loads the cached guide at once, then refreshes it from the web if older than 12 h.</summary>
    public static async Task StartAsync()
    {
        if (File.Exists(ZipPath)) await Task.Run(() => Load(ZipPath));
        Updated?.Invoke();
        if (!File.Exists(ZipPath) || DateTime.UtcNow - File.GetLastWriteTimeUtc(ZipPath) > TimeSpan.FromHours(12))
        {
            try
            {
                var bytes = await Http.GetByteArrayAsync(Url);
                Directory.CreateDirectory(Dir);
                await File.WriteAllBytesAsync(ZipPath, bytes);
                await Task.Run(() => Load(ZipPath));
                Updated?.Invoke();
            }
            catch (Exception ex) when (Expected.Any(ex)) { } // offline or a damaged download: keep the cached guide
        }
    }

    static void Load(string zip)
    {
        var guide = new Dictionary<string, List<Show>>();
        var from = DateTimeOffset.Now.AddHours(-6);
        using var archive = ZipFile.OpenRead(zip);
        var entry = archive.Entries.FirstOrDefault(e => e.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));
        if (entry is null) return;
        using var reader = XmlReader.Create(entry.Open(), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, IgnoreWhitespace = true });
        while (reader.ReadToFollowing("programme"))
        {
            var ch = reader.GetAttribute("channel");
            var start = ParseTime(reader.GetAttribute("start"));
            var stop = ParseTime(reader.GetAttribute("stop"));
            string? title = null, sub = null;
            using (var inner = reader.ReadSubtree())
            {
                // ReadElementContentAsString already moves to the next node: calling Read() after it would skip the
                // element that follows <title> (the <sub-title> was lost — caught by EpgTests).
                inner.Read();
                while (!inner.EOF)
                {
                    if (inner.NodeType == XmlNodeType.Element && inner.Name == "title" && title is null) title = inner.ReadElementContentAsString();
                    else if (inner.NodeType == XmlNodeType.Element && inner.Name == "sub-title" && sub is null) sub = inner.ReadElementContentAsString();
                    else inner.Read();
                }
            }
            if (ch is null || title is null || start is null || stop is null || stop < from) continue;
            if (!guide.TryGetValue(ch, out var list)) guide[ch] = list = [];
            list.Add(new Show(title.Trim(), string.IsNullOrWhiteSpace(sub) ? null : sub.Trim(), start.Value, stop.Value));
        }
        foreach (var l in guide.Values) l.Sort((a, b) => a.Start.CompareTo(b.Start));
        _guide = guide;
    }

    // XMLTV time: "20261125010700 +0100"
    static DateTimeOffset? ParseTime(string? s) =>
        s is not null && DateTimeOffset.TryParseExact(s, "yyyyMMddHHmmss zzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;

    /// <summary>Every show of the guide, by XMLTV channel id (for <see cref="GuideSearch"/>).</summary>
    internal static IReadOnlyDictionary<string, List<Show>> Shows => _guide;

    internal static string? GuideId(Channel c)
    {
        if (Map.TryGetValue(c.Id, out var id)) return id;
        var root = (c.TvgId ?? c.Id).Split('@')[0];
        return _guide.ContainsKey(root) ? root : null;
    }

    /// <summary>The programme on now and the next one, or nulls when the channel is not in the guide.</summary>
    public static (Show? Now, Show? Next) For(Channel c)
    {
        if (c.Kind != "tv" || GuideId(c) is not { } id || !_guide.TryGetValue(id, out var list)) return (null, null);
        var now = DateTimeOffset.Now;
        var i = list.FindIndex(s => s.Start <= now && now < s.Stop);
        if (i < 0) return (null, list.FirstOrDefault(s => s.Start > now));
        return (list[i], i + 1 < list.Count ? list[i + 1] : null);
    }
}
