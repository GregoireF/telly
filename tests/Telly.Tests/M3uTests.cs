using System.IO;

namespace Telly.Tests;

public class M3uTests
{
    [Fact]
    public void Reads_attributes_headers_groups_and_audio()
    {
        const string text = """
            #EXTM3U
            #EXTINF:-1 tvg-id="TF1.fr" tvg-logo="https://x/tf1.png" group-title="General",TF1 (1080p) [Geo-blocked]
            #EXTVLCOPT:http-user-agent=Mozilla/5.0
            #EXTVLCOPT:http-referrer=https://example.org/
            https://cdn.example/tf1.m3u8
            #EXTINF:-1,Radio test
            https://cdn.example/radio.mp3
            #EXTGRP:News
            #EXTINF:-1,Kodi style
            https://cdn.example/k.m3u8|User-Agent=Telly%2F1&Referer=https%3A%2F%2Fr.example%2F
            """;
        var list = M3u.Parse(text, "test");

        Assert.Equal(3, list.Count);
        var tf1 = list[0];
        Assert.Equal("TF1", tf1.Name);                       // quality and labels removed
        Assert.Equal("TF1.fr", tf1.TvgId);
        Assert.Equal("Mozilla/5.0", tf1.UserAgent);
        Assert.Equal("https://example.org/", tf1.Referrer);
        Assert.Equal("https://x/tf1.png", tf1.Logo);
        Assert.Equal(Categories.Tnt, tf1.Category);

        Assert.Equal("radio", list[1].Kind);
        Assert.Equal("audio", list[1].Type);

        var kodi = list[2];
        Assert.Equal("https://cdn.example/k.m3u8", kodi.Url);  // headers cut from the URL
        Assert.Equal("Telly/1", kodi.UserAgent);
        Assert.Equal("https://r.example/", kodi.Referrer);
        Assert.Equal("Info", kodi.Category);                  // #EXTGRP:News
    }

    [Fact]
    public void Bare_url_list_gets_host_names()
    {
        var list = M3u.Parse("https://a.example/live.m3u8\nhttps://b.example/x.m3u8", "bare");
        Assert.Equal(["a.example", "b.example"], list.Select(c => c.Name));
    }

    [Fact]
    public void FreeTv_france_playlist_is_cleaned_and_filtered()
    {
        var list = M3u.Parse(File.ReadAllText(TestSetup.DataFile("freetv-france.m3u8")), "Free-TV");
        Assert.NotEmpty(list);

        // Free-TV marks (Ⓖ Ⓓ Ⓨ) never reach the screen
        Assert.DoesNotContain(list, c => c.Name.Any(ch => ch is >= 'Ⓐ' and <= 'ⓩ'));
        // YouTube and Dailymotion links open as web pages, not as streams
        Assert.All(list.Where(c => c.Url.Contains("youtube.com", StringComparison.Ordinal)), c => Assert.Equal("page", c.Type));
        // kids, other regions and Africa are hidden; W9 and M6 stay (the user's choice to import them)
        Assert.False(list.First(c => c.Name.StartsWith("Gulli", StringComparison.Ordinal)).Keep);
        Assert.False(list.First(c => c.Name == "TV Alsace").Keep);
        Assert.False(list.First(c => c.Name == "Africanews").Keep);
        Assert.True(list.First(c => c.Name == "W9").Keep);
        Assert.True(list.First(c => c.Name == "M6").Keep);
    }

    [Theory]
    [InlineData("https://github.com/Free-TV/IPTV", "https://raw.githubusercontent.com/Free-TV/IPTV/master/playlists/playlist_france.m3u8")]
    [InlineData("https://github.com/iptv-org/iptv/", "https://iptv-org.github.io/iptv/countries/fr.m3u")]
    public void Known_repository_pages_point_to_their_french_playlist(string page, string playlist) =>
        Assert.Equal(playlist, UserLists.KnownPlaylist(new Uri(page))?.ToString());

    [Fact]
    public void Other_links_are_left_alone() => Assert.Null(UserLists.KnownPlaylist(new Uri("https://example.org/list.m3u")));

    [Theory]
    [InlineData("RMC Life (ex-Chérie 25)", "RMC Life")]
    [InlineData("BFM TV", "BFMTV")]
    [InlineData("franceinfo:", "franceinfo")]
    [InlineData("France 24 HD", "France 24")]
    public void Same_channel_is_recognised_under_other_spellings(string a, string b) =>
        Assert.Equal(UserLists.Key(b), UserLists.Key(a));
}
