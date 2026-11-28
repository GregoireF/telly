using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Telly;

/// <summary>One channel of channels.json, or of a list the viewer added. Fields: docs/reference/channel-format.md.</summary>
public sealed class Channel
{
    public string Id { get; set; } = "";
    public int Number { get; set; }
    public string Name { get; set; } = "";

    /// <summary><c>tv</c> or <c>radio</c>.</summary>
    public string Kind { get; set; } = "tv";

    /// <summary>How <see cref="Url"/> is played: <c>hls</c>, <c>audio</c>, <c>page</c>, or a broadcaster API (<see cref="Resolver"/>).</summary>
    public string Type { get; set; } = "hls";

    public string SourceClass { get; set; } = "";
    public string Url { get; set; } = "";

    /// <summary>A second direct stream, tried in turn with <see cref="Url"/> once it failed twice.</summary>
    public string? Backup { get; set; }

    /// <summary>Radio: the light stream; <see cref="Url"/> is the medium one.</summary>
    public string? Low { get; set; }

    /// <summary>Radio: the best stream (Radio France AAC 192 kbit/s).</summary>
    public string? High { get; set; }

    /// <summary>The official live page, opened when the broadcaster's CDN refuses Telly's player.</summary>
    public string? FallbackPage { get; set; }

    public string Provenance { get; set; } = "";
    public string? Category { get; set; }

    /// <summary>Radio screen filter: Info, Musique or Culture.</summary>
    public string? Family { get; set; }

    /// <summary>XMLTV id (M3U <c>tvg-id</c>), to find the channel in the TV guide.</summary>
    public string? TvgId { get; set; }

    public List<string> Labels { get; set; } = [];
    public string? Logo { get; set; }

    /// <summary>An HTTP header the source requires (M3U <c>#EXTVLCOPT</c>); otherwise Telly sends <see cref="Net.UserAgent"/>.</summary>
    public string? UserAgent { get; set; }

    /// <inheritdoc cref="UserAgent"/>
    public string? Referrer { get; set; }

    /// <summary>Imported channels: false when <see cref="ImportFilter"/> hides it.</summary>
    [JsonIgnore] public bool Keep { get; set; } = true;

    /// <summary>The platform says the live is off (Dailymotion « Contenu non disponible »): hidden until it is back.</summary>
    [JsonIgnore] public bool Unavailable { get; set; }

    public bool UsesVlc => Type != "page";

    /// <summary>Radios have numbers too (101…), typed like TV channels.</summary>
    public string Badge => Number.ToString();
}

/// <summary>Telly's own channels: the last verified daily list (<see cref="ChannelFeed"/>), else the one shipped.</summary>
public static class ChannelStore
{
    sealed class Root { public List<Channel> Channels { get; set; } = []; }

    static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static List<Channel> Load()
    {
        foreach (var path in new[] { ChannelFeed.CachePath, Path.Combine(AppContext.BaseDirectory, "channels.json") })
            if (Read(path) is { Count: > 0 } list) return list;
        return [];
    }

    static List<Channel>? Read(string path)
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<Root>(File.ReadAllText(path), Options)?.Channels : null; }
        catch (Exception ex) when (Expected.Disk(ex) || Expected.Data(ex)) { return null; } // the next one is tried
    }
}
