using System.Net;

namespace Telly.Tests;

public class ResolverTests
{
    const string Dm = "https://www.dailymotion.com/player/metadata/video/";
    const string Tf1 = "https://mediainfo.tf1.fr/mediainfocombo/";
    const string Arte = "https://api.arte.tv/api/player/v2/config/";
    const string Ftv = "https://k7.ftven.fr/videos/";

    static Channel Ch(string type, string url) => new() { Id = "x", Type = type, Url = url };

    [Theory]
    [InlineData("hls", "https://a.example/live.m3u8", "hls")]
    [InlineData("audio", "https://a.example/radio.aac", "audio")]
    public async Task Direct_streams_are_played_as_they_are(string type, string url, string kind)
    {
        var s = await Resolver.ResolveAsync(Ch(type, url));
        Assert.Equal(url, s.Url);
        Assert.Equal(kind, s.Kind);
    }

    [Theory]
    [InlineData(0, "https://main/x.m3u8")]   // first try
    [InlineData(1, "https://main/x.m3u8")]   // quiet retry, same source
    [InlineData(2, "https://backup/y.m3u8")] // then the backup…
    [InlineData(3, "https://main/x.m3u8")]   // …and the main one in turn
    [InlineData(4, "https://backup/y.m3u8")]
    public async Task A_channel_with_a_backup_alternates_after_the_quiet_retry(int failures, string expected)
    {
        var c = Ch("hls", "https://main/x.m3u8");
        c.Backup = "https://backup/y.m3u8";
        Assert.Equal(expected, (await Resolver.ResolveAsync(c, failures)).Url);
    }

    [Fact]
    public async Task Without_a_backup_the_main_source_is_always_tried() =>
        Assert.Equal("https://main/x.m3u8", (await Resolver.ResolveAsync(Ch("hls", "https://main/x.m3u8"), 4)).Url);

    [Fact]
    public void Every_backup_is_a_direct_https_stream() =>
        Assert.All(ChannelStore.Load().Where(c => c.Backup is not null), c => Assert.StartsWith("https://", c.Backup, StringComparison.Ordinal));

    [Fact]
    public async Task Unknown_types_are_refused() =>
        await Assert.ThrowsAsync<NotSupportedException>(() => Resolver.ResolveAsync(Ch("page", "https://a.example/")));

    [Fact]
    public async Task Dailymotion_in_cmaf_keeps_its_stream_and_names_the_official_player()
    {
        const string master = """
            #EXTM3U
            #EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID="group_A1",NAME="fre",DEFAULT=YES,CHANNELS="2",URI="https://dm/audio.m3u8"
            #EXT-X-STREAM-INF:BANDWIDTH=782336,RESOLUTION=512x288,CODECS="avc1.420015,mp4a.40.5",AUDIO="group_A1"
            https://dm/video.m3u8
            """;
        using var net = new FakeNet()
            .On(Dm + "x3b68jn", """{"qualities":{"auto":[{"type":"application/x-mpegURL","url":"https://dm/live.m3u8"}]}}""")
            .On("https://dm/live.m3u8", master);
        var s = await Resolver.ResolveAsync(Ch("dailymotion", "x3b68jn"));
        Assert.Equal(("https://dm/live.m3u8", "hls", "https://geo.dailymotion.com/player.html?video=x3b68jn"), (s.Url, s.Kind, s.OfficialPlayer));
    }

    [Theory]
    [InlineData("#EXTM3U\n#EXT-X-STREAM-INF:BANDWIDTH=1,RESOLUTION=848x477\nhttps://dm/480.m3u8", false)] // L'Équipe: muxed TS
    [InlineData("#EXTM3U\n#EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID=\"a\",URI=\"https://dm/a.m3u8\"\n", true)]
    [InlineData("#EXTM3U\n#EXT-X-MAP:URI=\"init.mp4\"\n", true)]
    [InlineData("#EXTM3U\n#EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID=\"aac\",NAME=\"fre\",DEFAULT=YES\n", false)] // audio muxed in the variants
    public void Cmaf_is_told_from_classic_hls(string master, bool cmaf) => Assert.Equal(cmaf, Resolver.IsCmaf(master));

    [Fact]
    public async Task Dailymotion_gives_its_hls_stream()
    {
        using var net = new FakeNet().On(Dm + "x9", """{"qualities":{"auto":[{"type":"video/mp4","url":"https://dm/x.mp4"},{"type":"application/x-mpegURL","url":"https://dm/live.m3u8"}]}}""");
        var s = await Resolver.ResolveAsync(Ch("dailymotion", "x9"));
        Assert.Equal("https://dm/live.m3u8", s.Url);
        Assert.Equal("hls", s.Kind);
    }

    [Theory]
    [InlineData("""{"error":{"title":"Contenu non disponible"}}""", "Contenu non disponible")]
    [InlineData("""{"qualities":{"auto":[{"type":"video/mp4","url":"https://dm/x.mp4"}]}}""", "no HLS")]
    public async Task Dailymotion_errors_are_explained(string body, string message)
    {
        using var net = new FakeNet().On(Dm, body);
        var ex = await Assert.ThrowsAsync<ResolveException>(() => Resolver.ResolveAsync(Ch("dailymotion", "x9")));
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("hls", "hls")]
    [InlineData("dash", "dash")]
    public async Task Tf1_gives_the_stream_in_its_format(string format, string kind)
    {
        using var net = new FakeNet().On(Tf1 + "L_LCI", $$$"""{"delivery":{"code":200,"format":"{{{format}}}","url":"https://tf1/lci"}}""");
        var s = await Resolver.ResolveAsync(Ch("tf1", "L_LCI"));
        Assert.Equal("https://tf1/lci", s.Url);
        Assert.Equal(kind, s.Kind);
    }

    [Theory]
    [InlineData("""{"delivery":{"code":403,"error":"GEOBLOCKED"}}""", "403 GEOBLOCKED")]
    [InlineData("""{"delivery":{"code":200,"format":"dash","url":"u","drms":[{"type":"widevine"}]}}""", "DRM")]
    public async Task Tf1_refusals_and_drm_are_reported(string body, string message)
    {
        using var net = new FakeNet().On(Tf1, body);
        var ex = await Assert.ThrowsAsync<ResolveException>(() => Resolver.ResolveAsync(Ch("tf1", "L_TF1")));
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Arte_takes_the_first_hls_slot()
    {
        using var net = new FakeNet().On(Arte + "fr/LIVE", """
            {"data":{"attributes":{"streams":[
              {"slot":2,"protocol":"HLS_NG","url":"https://arte/2.m3u8"},
              {"slot":0,"protocol":"HTTPS","url":"https://arte/0.mp4"},
              {"slot":1,"protocol":"HLS","url":"https://arte/1.m3u8"}]}}}
            """);
        Assert.Equal("https://arte/1.m3u8", (await Resolver.ResolveAsync(Ch("arte", "fr"))).Url);
    }

    [Fact]
    public async Task Arte_without_hls_fails()
    {
        using var net = new FakeNet().On(Arte, """{"data":{"attributes":{"streams":[{"slot":0,"protocol":"HTTPS","url":"x"}]}}}""");
        await Assert.ThrowsAsync<ResolveException>(() => Resolver.ResolveAsync(Ch("arte", "fr")));
    }

    [Fact]
    public async Task FranceTv_signs_the_stream_with_its_akamai_token()
    {
        using var net = new FakeNet()
            .On(Ftv + "abc", """{"video":{"url":"https://ftv/master.m3u8","token":{"akamai":"https://hdfauth.ftven.fr/esi/TA"}}}""")
            .On("https://hdfauth.ftven.fr/esi/TA?format=json", """{"url":"https://ftv/signed.m3u8"}""");
        var s = await Resolver.ResolveAsync(Ch("francetv", "abc"));
        Assert.Equal("https://ftv/signed.m3u8", s.Url);
        Assert.Equal("hls", s.Kind);
    }

    [Fact]
    public async Task FranceTv_token_given_as_text_keeps_its_own_query()
    {
        using var net = new FakeNet()
            .On(Ftv, """{"video":{"url":"https://ftv/master.mpd","token":"https://hdfauth.ftven.fr/esi/TA?a=1"}}""")
            .On("https://hdfauth.ftven.fr/esi/TA?a=1&format=json", """{"url":"https://ftv/signed.mpd"}""");
        Assert.Equal("dash", (await Resolver.ResolveAsync(Ch("francetv", "abc"))).Kind);
    }

    [Fact]
    public async Task FranceTv_without_token_and_its_errors()
    {
        using (new FakeNet().On(Ftv, """{"video":{"url":"https://ftv/plain.m3u8"}}"""))
            Assert.Equal("https://ftv/plain.m3u8", (await Resolver.ResolveAsync(Ch("francetv", "abc"))).Url);
        using (new FakeNet().On(Ftv, """{"code":404,"message":"introuvable"}"""))
        {
            var ex = await Assert.ThrowsAsync<ResolveException>(() => Resolver.ResolveAsync(Ch("francetv", "abc")));
            Assert.Contains("404 introuvable", ex.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task An_html_error_page_becomes_a_clear_message()
    {
        using var net = new FakeNet().On(Tf1, "<html>Service Unavailable</html>", HttpStatusCode.ServiceUnavailable);
        var ex = await Assert.ThrowsAsync<ResolveException>(() => Resolver.ResolveAsync(Ch("tf1", "L_LCI")));
        Assert.Equal("HTTP 503 mediainfo.tf1.fr", ex.Message);
    }

    [Fact]
    public async Task Availability_only_trusts_an_explicit_answer()
    {
        Assert.True(await Resolver.IsAvailableAsync(Ch("hls", "https://a/")));
        using (new FakeNet().On(Dm, """{"error":{"title":"Contenu non disponible"}}"""))
            Assert.False(await Resolver.IsAvailableAsync(Ch("dailymotion", "x9")));
        using (new FakeNet().On(Dm, """{"qualities":{}}"""))
            Assert.True(await Resolver.IsAvailableAsync(Ch("dailymotion", "x9")));
        // Offline: never hide a channel by mistake.
        Assert.True(await Resolver.IsAvailableAsync(Ch("dailymotion", "x9")));
    }
}
