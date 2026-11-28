using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;

namespace Telly.Tests;

public class WeatherTests
{
    [Fact]
    public async Task City_search_reads_department_or_region()
    {
        using var net = new FakeNet().On("https://geocoding-api.open-meteo.com/", """
            {"results":[
              {"name":"Arras","admin2":"Pas-de-Calais","latitude":50.29,"longitude":2.78},
              {"name":"Lille","admin1":"Hauts-de-France","latitude":50.63,"longitude":3.06}]}
            """);
        var cities = await Weather.SearchAsync("arras");
        Assert.Equal(2, cities.Count);
        Assert.Equal(new Weather.City("Arras", "Pas-de-Calais", 50.29, 2.78), cities[0]);
        Assert.Equal("Hauts-de-France", cities[1].Region);
        Assert.Contains("name=arras", net.Calls[0].AbsoluteUri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task City_search_without_result_or_offline_gives_nothing()
    {
        using (new FakeNet().On("https://geocoding-api.open-meteo.com/", "{}"))
            Assert.Empty(await Weather.SearchAsync("zzz"));
        Assert.Empty(await Weather.SearchAsync("offline"));
    }

    [Fact]
    public async Task Current_weather_for_the_chosen_place()
    {
        using var net = new FakeNet().On("https://api.open-meteo.com/", """{"current":{"temperature_2m":-1.5,"weather_code":3}}""");
        var now = await Weather.GetAsync();
        Assert.Equal(new Weather.Now(-1.5, 3), now);
        Assert.Contains("latitude=48.8566", net.Calls[0].ToString(), StringComparison.Ordinal); // invariant culture, not "48,8566"
        Assert.Equal(Prefs.Current.City, Weather.Place);
    }

    [Fact]
    public async Task Weather_offline_is_simply_hidden() => Assert.Null(await Weather.GetAsync());

    [Theory]
    [InlineData(0, "M12,8")]
    [InlineData(3, "M7 18h10")]
    [InlineData(45, "M4 10h16")]
    [InlineData(61, "M8 17l-1 3")]
    [InlineData(81, "M8 17l-1 3")]
    [InlineData(73, "M8 18h.01")]
    [InlineData(95, "M12 14l-2 4")]
    [InlineData(4, "M7 18h10")]
    public void Each_weather_code_has_an_icon(int code, string part) =>
        Assert.Contains(part, Weather.Icon(code), StringComparison.Ordinal);
}

public class ChannelFeedRefreshTests : IDisposable
{
    const string Url = "https://feed.test/channels.json";
    // The shipped list, signed for each test with a throwaway Ed25519 key that Telly is told to trust.
    readonly byte[] _json = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "channels.json"));
    readonly string _sig;
    readonly string _realKey = ChannelFeed.PublicKeyPem;

    public ChannelFeedRefreshTests()
    {
        File.Delete(ChannelFeed.CachePath);
        var ed25519 = NSec.Cryptography.SignatureAlgorithm.Ed25519;
        using var key = NSec.Cryptography.Key.Create(ed25519);
        _sig = Convert.ToBase64String(ed25519.Sign(key, _json));
        ChannelFeed.PublicKeyPem = Encoding.ASCII.GetString(key.PublicKey.Export(NSec.Cryptography.KeyBlobFormat.PkixPublicKeyText));
    }

    public void Dispose()
    {
        ChannelFeed.PublicKeyPem = _realKey;
        File.Delete(ChannelFeed.CachePath); // later tests must read the shipped list
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void A_list_with_a_channel_kept_on_plain_http_on_purpose_is_still_accepted()
    {
        var items = Enumerable.Range(0, 25).Select(i => $$"""{"id":"c{{i}}","type":"hls","url":"https://s/{{i}}"}""")
            .Append("""{"id":"streambox-31","type":"hls","url":"http://tv.streambox.fr/31.m3u8"}""");
        Assert.True(ChannelFeed.Sane(Encoding.UTF8.GetBytes($$"""{"channels":[{{string.Join(",", items)}}]}"""), out var why), why);
    }

    [Fact]
    public async Task A_signed_list_is_cached_for_the_next_start()
    {
        using var net = new FakeNet().On(Url + ".sig", _sig).On(Url, _json);
        await ChannelFeed.RefreshAsync(Url);
        Assert.Equal(_json, File.ReadAllBytes(ChannelFeed.CachePath));
        var written = File.GetLastWriteTimeUtc(ChannelFeed.CachePath);
        await ChannelFeed.RefreshAsync(Url); // same list again: the file is not rewritten
        Assert.Equal(written, File.GetLastWriteTimeUtc(ChannelFeed.CachePath));
        Assert.Contains(ChannelStore.Load(), c => c.Id == "france2");
    }

    [Fact]
    public async Task A_list_with_a_wrong_signature_is_refused()
    {
        var tampered = (byte[])_json.Clone();
        tampered[100] ^= 1;
        using var net = new FakeNet().On(Url + ".sig", _sig).On(Url, tampered);
        await ChannelFeed.RefreshAsync(Url);
        Assert.False(File.Exists(ChannelFeed.CachePath));
        Assert.Contains(Journal.Read(DateTime.Today), e => e.Text.Contains("signature invalide", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Offline_or_no_repository_keeps_what_we_have()
    {
        await ChannelFeed.RefreshAsync(Url);
        await ChannelFeed.RefreshAsync(); // Config.GitHubRepo is empty until the repository exists
        Assert.False(File.Exists(ChannelFeed.CachePath));
    }

    [Theory]
    [InlineData("""{"channels":[{"type":"hls","url":"https://a"}]}""", "trop peu")]
    [InlineData("not json", "")]
    public void Sanity_check_rejects_small_or_broken_lists(string json, string why)
    {
        Assert.False(ChannelFeed.Sane(Encoding.UTF8.GetBytes(json), out var reason));
        Assert.Contains(why, reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Sanity_check_rejects_plain_http_streams()
    {
        var items = Enumerable.Range(0, 25).Select(i => $$"""{"type":"hls","url":"https://s/{{i}}"}""").Append("""{"type":"audio","url":"http://plain/radio"}""");
        Assert.False(ChannelFeed.Sane(Encoding.UTF8.GetBytes($$"""{"channels":[{{string.Join(",", items)}}]}"""), out var why));
        Assert.Contains("http://plain/radio", why, StringComparison.Ordinal);
        Assert.True(ChannelFeed.Sane(_json, out _));
    }
}

public class EpgDownloadTests
{
    static string T(DateTimeOffset t) => t.ToString("yyyyMMddHHmmss zzz", System.Globalization.CultureInfo.InvariantCulture).Replace(":", "", StringComparison.Ordinal);
    static string Zip => Path.Combine(TestSetup.DataDir, "epg", "xmltv_tnt.zip");

    static byte[] GuideZip(string channel, string title)
    {
        var now = DateTimeOffset.Now;
        var xml = $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <tv>
              <programme start="{T(now.AddMinutes(-10))}" stop="{T(now.AddMinutes(50))}" channel="{channel}"><title> {title} </title><sub-title> </sub-title></programme>
              <programme start="{T(now.AddHours(-9))}" stop="{T(now.AddHours(-8))}" channel="{channel}"><title>Trop vieux</title></programme>
              <programme start="bad" stop="{T(now)}" channel="{channel}"><title>Sans début</title></programme>
            </tv>
            """;
        using var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        using (var w = new StreamWriter(z.CreateEntry("xmltv_tnt.xml").Open())) w.Write(xml);
        return ms.ToArray();
    }

    [Fact]
    public async Task An_old_guide_is_downloaded_again_and_used()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Zip)!);
        File.WriteAllBytes(Zip, GuideZip("LCI.fr", "Ancien"));
        File.SetLastWriteTimeUtc(Zip, DateTime.UtcNow.AddDays(-1));
        using var net = new FakeNet().On("https://xmltvfr.fr/xmltv/xmltv_tnt.zip", GuideZip("LCI.fr", "Nouveau"));
        var updates = 0;
        void Count() => updates++;
        Epg.Updated += Count;
        try { await Epg.StartAsync(); }
        finally { Epg.Updated -= Count; }

        var (now, next) = Epg.For(new Channel { Id = "lci", Kind = "tv" });
        Assert.Equal("Nouveau", now?.Title);   // trimmed
        Assert.Null(now?.SubTitle);            // blank sub-title ignored
        Assert.Null(next);
        Assert.Equal(2, updates);              // cached guide, then the fresh one
    }

    [Fact]
    public async Task Offline_the_cached_guide_stays()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Zip)!);
        File.WriteAllBytes(Zip, GuideZip("T18.fr", "En cache"));
        File.SetLastWriteTimeUtc(Zip, DateTime.UtcNow.AddDays(-1));
        await Epg.StartAsync();
        Assert.Equal("En cache", Epg.For(new Channel { Id = "x", TvgId = "T18.fr@SD", Kind = "tv" }).Now?.Title);
    }

    [Fact]
    public void Radios_and_unknown_channels_have_no_guide()
    {
        Assert.Equal((null, null), Epg.For(new Channel { Id = "fip", Kind = "radio" }));
        Assert.Equal((null, null), Epg.For(new Channel { Id = "nowhere", Kind = "tv" }));
    }

    [Fact]
    public void Progress_stays_between_zero_and_one()
    {
        var now = DateTimeOffset.Now;
        var s = new Epg.Show("x", null, now, now.AddHours(1));
        Assert.Equal(0, s.Progress(now.AddHours(-1)));
        Assert.Equal(1, s.Progress(now.AddHours(2)));
    }
}

public class UserListsLinkTests
{
    const string Playlist = "#EXTM3U\n#EXTINF:-1 tvg-id=\"W9.fr\",W9\nhttps://w9.example/live.m3u8\n";

    [Fact]
    public async Task A_github_page_link_adds_its_french_playlist()
    {
        using var net = new FakeNet().On("https://raw.githubusercontent.com/Free-TV/IPTV/master/playlists/playlist_france.m3u8", Playlist);
        var (count, name) = await UserLists.AddAsync("  \"https://github.com/Free-TV/IPTV\"  ");
        Assert.Equal(1, count);
        Assert.Equal("playlist_france (raw.githubusercontent.com)", name);
        Assert.Contains(UserLists.Sources(), s => s.Url == "https://raw.githubusercontent.com/Free-TV/IPTV/master/playlists/playlist_france.m3u8");
    }

    [Fact]
    public async Task A_web_page_is_refused_with_an_explanation()
    {
        using var net = new FakeNet().On("https://site.example/", "<!doctype html><html></html>");
        var ex = await Assert.ThrowsAsync<FormatException>(() => UserLists.AddAsync("https://site.example/tv"));
        Assert.Contains("page web", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("#EXTM3U\n#EXT-X-STREAM-INF:BANDWIDTH=800000\nlow/index.m3u8\n")] // an HLS stream starts with #EXTM3U too
    [InlineData("binary-stream")]
    public async Task A_direct_stream_link_becomes_one_channel(string body)
    {
        using var net = new FakeNet().On("https://cdn.example/", body);
        var (count, name) = await UserLists.AddAsync("https://cdn.example/news/live.m3u8");
        Assert.Equal(1, count);
        Assert.Equal("live (cdn.example)", name);
    }

    [Fact]
    public async Task A_dead_link_is_reported() =>
        await Assert.ThrowsAsync<System.Net.Http.HttpRequestException>(() => UserLists.AddAsync("https://gone.example/list.m3u"));

    [Fact]
    public async Task An_empty_list_is_refused()
    {
        using var net = new FakeNet().On("https://empty.example/", "#EXTM3U\n#EXTINF:-1,Nothing\n");
        await Assert.ThrowsAsync<FormatException>(() => UserLists.AddAsync("https://empty.example/list.m3u"));
    }

    [Fact]
    public async Task Refresh_only_adds_new_channels_and_survives_a_dead_link()
    {
        using (new FakeNet().On("https://refresh.example/", Playlist))
            await UserLists.AddAsync("https://refresh.example/tv.m3u");
        using (new FakeNet().On("https://refresh.example/", Playlist + "#EXTINF:-1,6ter\nhttps://6ter.example/live.m3u8\n"))
            Assert.True(await UserLists.RefreshAsync());
        using (new FakeNet().On("https://refresh.example/", Playlist))
            Assert.False(await UserLists.RefreshAsync());   // nothing new, nothing removed
        Assert.False(await UserLists.RefreshAsync());       // offline: nothing lost
        Assert.Contains(UserLists.LoadChannels([]), c => c.Name == "6ter");
    }

    [Fact]
    public async Task A_file_can_be_added_removed_and_the_tv_exported()
    {
        var dir = TestSetup.TempDir();
        var file = Path.Combine(dir, "ma-tele.m3u");
        File.WriteAllText(file, "#EXTM3U\n#EXTINF:-1,Locale TV\nhttps://locale.example/tv.m3u8\n");
        var (count, name) = await UserLists.AddAsync(file);
        Assert.Equal((1, "ma-tele"), (count, name));
        var id = UserLists.Sources().Single(s => s.Name == "ma-tele").Id;

        var tv = new[]
        {
            new Channel { Id = "a", Number = 1, Name = "A", Url = "https://a/live.m3u8", Logo = "https://a/logo.png", Category = "Info", UserAgent = "UA", Referrer = "https://r/" },
            new Channel { Id = "p", Number = 2, Name = "Page", Type = "page", Url = "https://p/" },
        };
        var exported = File.ReadAllText(UserLists.Export(tv, Path.Combine(dir, "export.m3u")));
        Assert.Contains("tvg-chno=\"1\" tvg-logo=\"https://a/logo.png\" group-title=\"Info\",A", exported, StringComparison.Ordinal);
        Assert.Contains("#EXTVLCOPT:http-user-agent=UA", exported, StringComparison.Ordinal);
        Assert.Contains("#EXTVLCOPT:http-referrer=https://r/", exported, StringComparison.Ordinal);
        Assert.DoesNotContain("https://p/", exported, StringComparison.Ordinal); // web pages are not streams

        UserLists.Remove(id);
        Assert.DoesNotContain(UserLists.Sources(), s => s.Id == id);
    }

    [Fact]
    public async Task Removing_every_list_leaves_nothing()
    {
        await UserLists.AddAsync("#EXTM3U\n#EXTINF:-1,Collée\nhttps://colle.example/tv.m3u8\n");
        UserLists.RemoveAll();
        Assert.Empty(UserLists.Sources());
        Assert.Empty(UserLists.LoadChannels([]));
    }

    [Fact]
    public void Imported_channels_skip_numbers_and_names_telly_already_has()
    {
        var dir = Path.Combine(TestSetup.DataDir, "imports");
        UserLists.RemoveAll();
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "index.json"), """[{"Id":"l1","Name":"L"}]""");
        File.WriteAllText(Path.Combine(dir, "l1.m3u"), "#EXTM3U\n#EXTINF:-1,BFM TV\nhttps://b/x.m3u8\n#EXTINF:-1,Nouvelle\nhttps://n/x.m3u8\n");
        var list = UserLists.LoadChannels([new Channel { Name = "BFMTV", Number = UserLists.FirstNumber }]);
        var only = Assert.Single(list);
        Assert.Equal(("Nouvelle", UserLists.FirstNumber + 1), (only.Name, only.Number));
        File.WriteAllText(Path.Combine(dir, "index.json"), "{broken");
        Assert.Empty(UserLists.Sources());
        UserLists.RemoveAll();
    }
}
