using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Telly;

/// Turns a channel entry into a playable stream URL by calling the broadcaster's own player API,
/// the same way open-source tools do (streamlink plugins: dailymotion, tf1, artetv; yt-dlp: francetv).
/// No DRM is handled: a DRM-only answer is reported as a failure and the app falls back to the official page.
public static partial class Resolver
{
    static readonly HttpClient Http = Net.Client(TimeSpan.FromSeconds(15));

    /// <summary>A playable address.</summary>
    /// <param name="Url">The stream.</param>
    /// <param name="Kind"><c>hls</c>, <c>dash</c> or <c>audio</c>.</param>
    /// <param name="OfficialPlayer">For a CMAF live (which LibVLC 3 cannot read): the broadcaster's own player page.</param>
    public sealed record StreamSource(string Url, string Kind, string? OfficialPlayer = null);

    /// <summary>
    /// The source to play after <paramref name="failures"/> failed starts: the main one first (and its quiet retry),
    /// then the backup stream and the main one in turn, so a channel with two sources survives one of them dropping.
    /// </summary>
    public static Task<StreamSource> ResolveAsync(Channel c, int failures, CancellationToken ct = default) =>
        UsesBackup(c, failures) ? Task.FromResult(new StreamSource(c.Backup!, "hls")) : ResolveAsync(c, ct);

    public static bool UsesBackup(Channel c, int failures) => c.Backup is { Length: > 0 } && failures >= 2 && failures % 2 == 0;

    public static async Task<StreamSource> ResolveAsync(Channel c, CancellationToken ct = default) => c.Type switch
    {
        "hls" => new(c.Url, "hls"),
        "audio" => new(c.Url, "audio"),
        "dailymotion" => await DailymotionAsync(c.Url, ct),
        "tf1" => await Tf1Async(c.Url, ct),
        "arte" => await ArteAsync(c.Url, ct),
        "francetv" => await FranceTvAsync(c.Url, ct),
        _ => throw new NotSupportedException(c.Type)
    };

    // Dailymotion player metadata (streamlink plugins/dailymotion.py).
    static async Task<StreamSource> DailymotionAsync(string videoId, CancellationToken ct)
    {
        using var doc = await GetJsonAsync($"https://www.dailymotion.com/player/metadata/video/{videoId}", ct);
        var root = doc.RootElement;
        if (root.TryGetProperty("error", out var err))
            throw new ResolveException("dailymotion: " + err.GetProperty("title").GetString());
        foreach (var q in root.GetProperty("qualities").GetProperty("auto").EnumerateArray())
            if (q.GetProperty("type").GetString() == "application/x-mpegURL")
            {
                var url = q.GetProperty("url").GetString()!;
                return new(url, "hls", await IsCmafAsync(url, ct) ? DailymotionPlayer(videoId) : null);
            }
        throw new ResolveException("dailymotion: no HLS");
    }

    /// <summary>Dailymotion's official embed player, full screen in WebView2 (TvMode.js starts it with sound).</summary>
    public static string DailymotionPlayer(string videoId) => $"https://geo.dailymotion.com/player.html?video={Uri.EscapeDataString(videoId)}";

    /// <summary>
    /// A CMAF live (fMP4 video with its sound in a separate track, as Dailymotion sometimes serves CNews):
    /// LibVLC 3 cannot play it, the browser engine can. An unreadable master is left to VLC.
    /// </summary>
    static async Task<bool> IsCmafAsync(string masterUrl, CancellationToken ct)
    {
        try { return IsCmaf(await Http.GetStringAsync(masterUrl, ct)); }
        catch (Exception ex) when (Expected.Network(ex)) { return false; }
    }

    internal static bool IsCmaf(string master) => CmafAudio().IsMatch(master) || master.Contains("#EXT-X-MAP", StringComparison.Ordinal);

    [GeneratedRegex(@"#EXT-X-MEDIA:[^\r\n]*TYPE=AUDIO[^\r\n]*URI=")]
    private static partial Regex CmafAudio();

    // TF1 group mediainfo (streamlink plugins/tf1.py). Channel id e.g. L_LCI, L_TF1.
    static async Task<StreamSource> Tf1Async(string channelId, CancellationToken ct)
    {
        using var doc = await GetJsonAsync($"https://mediainfo.tf1.fr/mediainfocombo/{channelId}?context=MYTF1&pver=5015000", ct);
        var d = doc.RootElement.GetProperty("delivery");
        var code = d.GetProperty("code").GetInt32();
        if (code != 200) throw new ResolveException($"tf1: {code} {d.GetPropertyOrNull("error")}");
        var format = d.GetProperty("format").GetString();
        if (d.TryGetProperty("drms", out var drms) && drms.ValueKind == JsonValueKind.Array && drms.GetArrayLength() > 0)
            throw new ResolveException("tf1: DRM");
        return new(d.GetProperty("url").GetString()!, format == "dash" ? "dash" : "hls");
    }

    // Arte player config (streamlink plugins/artetv.py). Argument = language, e.g. "fr".
    static async Task<StreamSource> ArteAsync(string lang, CancellationToken ct)
    {
        using var doc = await GetJsonAsync($"https://api.arte.tv/api/player/v2/config/{lang}/LIVE", ct);
        var streams = doc.RootElement.GetProperty("data").GetProperty("attributes").GetProperty("streams")
            .EnumerateArray().OrderBy(s => s.GetProperty("slot").GetInt32());
        foreach (var s in streams)
            if (s.GetProperty("protocol").GetString()!.Contains("HLS"))
                return new(s.GetProperty("url").GetString()!, "hls");
        throw new ResolveException("arte: no HLS");
    }

    // France Télévisions (yt-dlp extractor/francetv.py). Argument = live video id (uuid).
    static async Task<StreamSource> FranceTvAsync(string videoId, CancellationToken ct)
    {
        using var doc = await GetJsonAsync(
            $"https://k7.ftven.fr/videos/{videoId}?device_type=mobile&browser=safari&domain=www.france.tv", ct);
        var root = doc.RootElement;
        if (root.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.Number)
            throw new ResolveException($"francetv: {code.GetInt32()} {root.GetPropertyOrNull("message")}");
        var video = root.GetProperty("video");
        var url = video.GetProperty("url").GetString()!;
        string? tokenUrl = video.TryGetProperty("token", out var tok)
            ? tok.ValueKind == JsonValueKind.String ? tok.GetString()
              : tok.TryGetProperty("akamai", out var ak) ? ak.GetString() : null
            : null;
        if (tokenUrl is not null)
        {
            var sep = tokenUrl.Contains('?') ? '&' : '?';
            using var signed = await GetJsonAsync($"{tokenUrl}{sep}format=json&url={Uri.EscapeDataString(url)}", ct);
            url = signed.RootElement.GetProperty("url").GetString()!;
        }
        return new(url, url.Contains(".mpd") ? "dash" : "hls");
    }

    /// <summary>
    /// Quick availability probe for channels whose platform says so explicitly (Dailymotion: "Contenu non disponible"
    /// when a live is off). Other types are assumed available. Network errors count as available (no false hiding).
    /// </summary>
    public static async Task<bool> IsAvailableAsync(Channel c, CancellationToken ct = default)
    {
        if (c.Type != "dailymotion") return true;
        try
        {
            using var doc = await GetJsonAsync($"https://www.dailymotion.com/player/metadata/video/{c.Url}", ct);
            return !doc.RootElement.TryGetProperty("error", out _);
        }
        catch (Exception ex) when (Expected.Network(ex) || Expected.Data(ex)) { return true; } // unknown: let playback decide
    }

    static async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct)
    {
        using var resp = await Http.GetAsync(url, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode && !body.TrimStart().StartsWith('{'))
            throw new ResolveException($"HTTP {(int)resp.StatusCode} {new Uri(url).Host}");
        return JsonDocument.Parse(body);
    }

    static string? GetPropertyOrNull(this JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) ? v.ToString() : null;
}

public sealed class ResolveException(string message) : Exception(message);
