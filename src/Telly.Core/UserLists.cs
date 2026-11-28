using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Telly;

/// <summary>
/// Playlists the viewer adds themselves (file, link or pasted text). They are kept in
/// %LOCALAPPDATA%\Telly\imports, outside the install folder, so they survive updates and
/// reinstalls. Telly ships none of them: what a user imports is their own choice.
/// </summary>
public static class UserLists
{
    public sealed class Source
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Url { get; set; }          // set when the list came from a link: refreshed at start-up
        public DateTime AddedAt { get; set; }
    }

    public const int FirstNumber = 1000;
    static string Dir => Path.Combine(Settings.Dir, "imports");
    static string IndexPath => Path.Combine(Dir, "index.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    static readonly HttpClient Http = Net.Client(TimeSpan.FromSeconds(20));

    public static List<Source> Sources()
    {
        try { return File.Exists(IndexPath) ? JsonSerializer.Deserialize<List<Source>>(File.ReadAllText(IndexPath), Json) ?? [] : []; }
        catch (Exception ex) when (Expected.Disk(ex) || Expected.Data(ex)) { return []; }
    }

    static void SaveSources(List<Source> s) { Directory.CreateDirectory(Dir); File.WriteAllText(IndexPath, JsonSerializer.Serialize(s, Json)); }

    /// <summary>
    /// Imported channels to show, numbered from 1000 in import order. Skipped: channels Telly already has
    /// (same name) and what <see cref="ImportFilter"/> hides. The saved lists themselves stay whole.
    /// </summary>
    public static List<Channel> LoadChannels(IReadOnlyCollection<Channel> builtIn)
    {
        var taken = builtIn.Select(c => c.Number).ToHashSet();
        var all = new List<Channel>();
        var seen = new HashSet<string>(builtIn.Select(c => Key(c.Name)));
        int n = FirstNumber;
        foreach (var s in Sources())
        {
            var path = Path.Combine(Dir, s.Id + ".m3u");
            if (!File.Exists(path)) continue;
            foreach (var c in M3u.Parse(File.ReadAllText(path), s.Name))
            {
                if (!c.Keep || !seen.Add(Key(c.Name))) continue;
                while (taken.Contains(n)) n++;
                c.Number = n++;
                all.Add(c);
            }
        }
        return all;
    }

    /// <summary>
    /// Adds whatever the user handed over: a file path, a link, or the text of a playlist.
    /// Returns how many channels it contains.
    /// </summary>
    public static async Task<(int count, string name)> AddAsync(string input)
    {
        input = input.Trim().Trim('"');
        string text, name; string? url = null;
        if (File.Exists(input)) { text = await File.ReadAllTextAsync(input); name = Path.GetFileNameWithoutExtension(input); }
        else if (Uri.TryCreate(input, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && !input.Contains('\n'))
        {
            // A known repository's page → its French playlist (people copy the GitHub address, not the raw file).
            if (KnownPlaylist(u) is { } known) u = known;
            text = await DownloadAsync(u); url = u.ToString(); name = NameFromUrl(u);
            // A web page is not a channel: say so instead of adding a broken entry.
            if (text.TrimStart().StartsWith('<'))
                throw new FormatException("Ce lien ouvre une page web, pas une liste de chaînes (.m3u). Copiez le lien de la liste elle-même.");
            // A bare stream link (not a playlist) becomes a one-channel list. An HLS stream also starts with
            // #EXTM3U, but its lines are #EXT-X-… tags: it is one channel, not a list of channels.
            if (!LooksLikeM3u(text) || IsHlsStream(text)) text = $"#EXTM3U\n#EXTINF:-1,{name}\n{url}\n";
        }
        else if (LooksLikeM3u(input) || input.Contains("://")) { text = input; name = "Liste collée"; }
        else throw new FormatException("Ce n'est ni un fichier, ni un lien, ni une liste M3U.");

        var count = M3u.Parse(text, name).Count;
        if (count == 0) throw new FormatException("Aucune chaîne trouvée dans cette liste.");

        var sources = Sources();
        var id = Hash(url ?? text);
        if (!sources.Any(s => s.Id == id))                     // re-adding the same link only merges new channels
            sources.Add(new Source { Id = id, Name = name, Url = url, AddedAt = DateTime.Now });
        MergeSave(id, text);
        SaveSources(sources);
        return (count, name);
    }

    /// <summary>
    /// Stores a list for good: the first copy is kept as is, later versions only ADD channels whose link
    /// is new. Nothing is ever removed automatically, even if the link dies or the list shrinks online.
    /// Only "retirer les listes" (Ctrl+Maj+Suppr) deletes. Returns true if something was added.
    /// </summary>
    static bool MergeSave(string id, string text)
    {
        Directory.CreateDirectory(Dir);
        var path = Path.Combine(Dir, id + ".m3u");
        if (!File.Exists(path)) { File.WriteAllText(path, Normalize(text), new UTF8Encoding(false)); return true; }

        var stored = File.ReadAllText(path);
        var known = Blocks(stored).Select(b => b.url).ToHashSet();
        var added = Blocks(text).Where(b => known.Add(b.url)).Select(b => b.block).ToList();
        if (added.Count == 0) return false;
        File.AppendAllText(path, (stored.EndsWith('\n') ? "" : "\n") + string.Join("\n", added) + "\n", new UTF8Encoding(false));
        return true;
    }

    static string Normalize(string t) => t.StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase) ? t : "#EXTM3U\n" + t;

    /// <summary>Raw blocks "#EXTINF… / #EXTVLCOPT… / url", keyed by url (Kodi "|headers" suffix stripped).</summary>
    static IEnumerable<(string url, string block)> Blocks(string text)
    {
        var pending = new List<string>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r').Trim();
            if (line.Length == 0 || line.StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase)) continue;
            pending.Add(line);
            if (!line.StartsWith('#'))
            {
                var pipe = line.IndexOf('|');
                yield return (pipe > 0 ? line[..pipe] : line, string.Join("\n", pending));
                pending.Clear();
            }
        }
    }

    /// <summary>Re-downloads lists that came from a link and adds their new channels. Offline or dead link: nothing lost.</summary>
    public static async Task<bool> RefreshAsync()
    {
        bool changed = false;
        foreach (var s in Sources().Where(s => s.Url is not null))
        {
            try
            {
                var text = await DownloadAsync(new Uri(s.Url!));
                if (LooksLikeM3u(text) && MergeSave(s.Id, text)) changed = true;
            }
            catch (Exception ex) when (Expected.Any(ex)) { } // offline or link gone: keep the last copy
        }
        return changed;
    }

    /// <summary>Removes one added list (asked explicitly in Réglages › Listes ajoutées).</summary>
    public static void Remove(string id)
    {
        var sources = Sources();
        sources.RemoveAll(s => s.Id == id);
        SaveSources(sources);
        try { File.Delete(Path.Combine(Dir, id + ".m3u")); } catch (Exception ex) when (Expected.Disk(ex)) { } // gone from the index: never shown again
    }

    public static void RemoveAll()
    {
        try { if (Directory.Exists(Dir)) Directory.Delete(Dir, recursive: true); } catch (Exception ex) when (Expected.Disk(ex)) { }
    }

    /// <summary>Writes the channels as one standard M3U (opens in Telly, VLC, Kodi…), to share a whole TV.</summary>
    public static string Export(IEnumerable<Channel> channels, string path)
    {
        var sb = new StringBuilder("#EXTM3U\n");
        foreach (var c in channels.Where(c => c.Type is "hls" or "audio"))
        {
            var attrs = $"tvg-id=\"{c.Id}\" tvg-chno=\"{c.Number}\"";
            if (c.Logo is not null) attrs += $" tvg-logo=\"{c.Logo}\"";
            if (c.Category is not null) attrs += $" group-title=\"{c.Category}\"";
            sb.Append($"#EXTINF:-1 {attrs},{c.Name}\n");
            if (c.UserAgent is not null) sb.Append($"#EXTVLCOPT:http-user-agent={c.UserAgent}\n");
            if (c.Referrer is not null) sb.Append($"#EXTVLCOPT:http-referrer={c.Referrer}\n");
            sb.Append(c.Url).Append('\n');
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        return path;
    }

    static async Task<string> DownloadAsync(Uri u)
    {
        using var resp = await Http.GetAsync(u, HttpCompletionOption.ResponseHeadersRead);
        resp.EnsureSuccessStatusCode();
        if (resp.Content.Headers.ContentLength > 30_000_000) throw new InvalidDataException("Liste trop grosse (plus de 30 Mo).");
        return await resp.Content.ReadAsStringAsync();
    }

    /// <summary>GitHub pages of the well-known public lists → the raw French playlist they publish.</summary>
    internal static Uri? KnownPlaylist(Uri u)
    {
        if (!u.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)) return null;
        return u.AbsolutePath.Trim('/').ToUpperInvariant() switch
        {
            "FREE-TV/IPTV" => new Uri("https://raw.githubusercontent.com/Free-TV/IPTV/master/playlists/playlist_france.m3u8"),
            "IPTV-ORG/IPTV" => new Uri("https://iptv-org.github.io/iptv/countries/fr.m3u"),
            _ => null,
        };
    }

    /// <summary>"BFM TV", "BFMTV", "Bfmtv HD" → "bfmtv": the same channel whatever the list calls it.</summary>
    internal static string Key(string name) =>
        System.Text.RegularExpressions.Regex.Replace(
            System.Text.RegularExpressions.Regex.Replace(name.ToLowerInvariant().Normalize(NormalizationForm.FormD), @"\p{Mn}|\([^)]*\)", ""),
            @"\b(hd|sd|fhd|uhd|4k|france|fr)\b|[^a-z0-9]", "");

    static bool IsHlsStream(string t) => t.Contains("#EXT-X-", StringComparison.OrdinalIgnoreCase) && !t.Contains("#EXTINF:-1", StringComparison.OrdinalIgnoreCase)
        && !t.Contains("tvg-", StringComparison.OrdinalIgnoreCase) && !t.Contains("#EXTINF:0", StringComparison.OrdinalIgnoreCase);

    static bool LooksLikeM3u(string t) => t.TrimStart('﻿', ' ', '\r', '\n').StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase);

    static string NameFromUrl(Uri u)
    {
        var file = Path.GetFileNameWithoutExtension(u.AbsolutePath);
        return string.IsNullOrWhiteSpace(file) || file is "index" or "playlist" ? u.Host : $"{file} ({u.Host})";
    }

    internal static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..12].ToLowerInvariant();
}

/// <summary>Tolerant M3U / M3U8 reader: #EXTINF attributes, #EXTGRP, #EXTVLCOPT headers, Kodi "|User-Agent=" suffixes, bare URL lists.</summary>
public static class M3u
{
    static readonly string[] Schemes = ["http://", "https://", "rtmp://", "rtmps://", "rtsp://", "udp://", "rtp://", "mms://"];

    public static List<Channel> Parse(string text, string listName)
    {
        var list = new List<Channel>();
        string? title = null, group = null, logo = null, tvgId = null, ua = null, referrer = null, extGroup = null;

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim().TrimStart('﻿');
            if (line.Length == 0) continue;

            if (line.StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase))
            {
                var (attrs, name) = SplitExtinf(line);
                title = name; group = Attr(attrs, "group-title"); logo = Attr(attrs, "tvg-logo"); tvgId = Attr(attrs, "tvg-id");
                ua = Attr(attrs, "http-user-agent") ?? Attr(attrs, "user-agent"); referrer = Attr(attrs, "http-referrer") ?? Attr(attrs, "referrer");
            }
            else if (line.StartsWith("#EXTGRP:", StringComparison.OrdinalIgnoreCase)) extGroup = line[8..].Trim();
            else if (line.StartsWith("#EXTVLCOPT:", StringComparison.OrdinalIgnoreCase))
            {
                var opt = line[11..];
                if (opt.StartsWith("http-user-agent=", StringComparison.OrdinalIgnoreCase)) ua = opt[16..];
                else if (opt.StartsWith("http-referrer=", StringComparison.OrdinalIgnoreCase)) referrer = opt[14..];
                else if (opt.StartsWith("http-referer=", StringComparison.OrdinalIgnoreCase)) referrer = opt[13..];
            }
            else if (!line.StartsWith('#') && Schemes.Any(s => line.StartsWith(s, StringComparison.OrdinalIgnoreCase)))
            {
                var url = line;
                var pipe = url.IndexOf('|');                         // Kodi style: url|User-Agent=x&Referer=y
                if (pipe > 0)
                {
                    foreach (var kv in url[(pipe + 1)..].Split('&'))
                    {
                        var p = kv.Split('=', 2);
                        if (p.Length != 2) continue;
                        var v = Uri.UnescapeDataString(p[1]);
                        if (p[0].Equals("User-Agent", StringComparison.OrdinalIgnoreCase)) ua = v;
                        else if (p[0].Equals("Referer", StringComparison.OrdinalIgnoreCase) || p[0].Equals("Referrer", StringComparison.OrdinalIgnoreCase)) referrer = v;
                    }
                    url = url[..pipe];
                }
                if (Uri.TryCreate(url, UriKind.Absolute, out var u))
                {
                    // iptv-org titles carry "(1080p)", "[Geo-blocked]", "[Not 24/7]": keep the channel name only.
                    // Free-TV marks: Ⓖ geo-blocked, Ⓓ Dailymotion, Ⓨ YouTube, Ⓢ SD (enclosed letters U+24B6–24E9).
                    var clean = System.Text.RegularExpressions.Regex.Replace(title ?? "", @"\s*(\(\d{3,4}[pi]\)|\[[^\]]*\]|[Ⓐ-ⓩ])", "").Trim().TrimEnd(':').Trim();
                    var name = string.IsNullOrWhiteSpace(clean) ? u.Host : clean;
                    bool audio = u.AbsolutePath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) || u.AbsolutePath.EndsWith(".aac", StringComparison.OrdinalIgnoreCase);
                    // YouTube / Dailymotion links are web pages, not streams: open them in the built-in web player.
                    bool page = u.Host.EndsWith("youtube.com", StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("youtu.be", StringComparison.OrdinalIgnoreCase)
                             || u.Host.EndsWith("dailymotion.com", StringComparison.OrdinalIgnoreCase);
                    list.Add(new Channel
                    {
                        Id = "imp-" + UserLists.Hash(url),
                        Name = name,
                        Kind = audio ? "radio" : "tv",
                        Type = page ? "page" : audio ? "audio" : "hls",
                        SourceClass = "user-import",
                        Url = url,
                        Category = Categories.FromGroup(group ?? extGroup, name, audio),
                        Logo = logo,
                        UserAgent = ua,
                        Referrer = referrer,
                        Provenance = $"Imported by the user from \"{listName}\"" + (tvgId is null ? "" : $" (tvg-id {tvgId})"),
                        Keep = ImportFilter.Keep(name, group ?? extGroup, tvgId),
                        TvgId = tvgId,
                    });
                }
                title = group = logo = tvgId = ua = referrer = null;   // #EXTGRP carries over until changed, as in VLC
            }
        }
        return list;
    }

    /// <summary>Splits "#EXTINF:-1 a="x, y" b="z",Name" at the first comma outside quotes.</summary>
    static (string attrs, string name) SplitExtinf(string line)
    {
        bool q = false;
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '"') q = !q;
            else if (line[i] == ',' && !q) return (line[..i], line[(i + 1)..].Trim());
        }
        return (line, "");
    }

    static string? Attr(string attrs, string key)
    {
        var m = System.Text.RegularExpressions.Regex.Match(attrs, $@"(?:^|\s){key}=""([^""]*)""", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return m.Success && m.Groups[1].Value.Length > 0 ? m.Groups[1].Value : null;
    }
}
