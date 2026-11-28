using System.IO;
using System.IO.Compression;

namespace Telly.Tests;

public class ChannelListTests
{
    readonly List<Channel> _list = ChannelStore.Load();

    [Fact]
    public void Shipped_list_loads() => Assert.True(_list.Count > 50);

    [Fact]
    public void Numbers_and_ids_are_unique()
    {
        Assert.Equal(_list.Count, _list.Select(c => c.Number).Distinct().Count());
        Assert.Equal(_list.Count, _list.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void Every_channel_sits_in_one_of_the_five_pills() =>
        Assert.All(_list, c => Assert.Contains(c.Category, Categories.All));
    [Fact]
    public void Direct_streams_and_logos_use_https() =>
        Assert.All(_list.Where(c => c.Type is "hls" or "audio" or "page"), c =>
        {
            if (!ChannelFeed.HttpOnly.Contains(c.Id)) Assert.StartsWith("https://", c.Url, StringComparison.Ordinal);
            if (c.Logo is not null) Assert.StartsWith("https://", c.Logo, StringComparison.Ordinal);
        });

    [Fact]
    public void Real_tnt_numbers_for_the_main_channels()
    {
        int N(string id) => _list.First(c => c.Id == id).Number;
        Assert.Equal(2, N("france2")); Assert.Equal(7, N("arte")); Assert.Equal(8, N("publicsenat"));
        Assert.Equal(13, N("bfmtv")); Assert.Equal(14, N("cnews")); Assert.Equal(15, N("lci"));
        Assert.Equal(16, N("franceinfo")); Assert.Equal(21, N("lequipe")); Assert.Equal(24, N("RMCDecouverte.fr@SD"));
    }

    [Fact]
    public void No_kids_channels_in_the_shipped_list() =>
        Assert.All(_list, c => Assert.True(ImportFilter.Keep(c.Name, null, null) || c.Kind == "radio", c.Name));
}

public class ChannelFeedTests
{
    // A throwaway Ed25519 key pair, made the way build/sign-channels.cs makes Telly's.
    static (byte[] Data, byte[] Signature, string PublicPem) SignedList()
    {
        var ed25519 = NSec.Cryptography.SignatureAlgorithm.Ed25519;
        using var key = NSec.Cryptography.Key.Create(ed25519);
        var data = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "channels.json"));
        var pem = System.Text.Encoding.ASCII.GetString(key.PublicKey.Export(NSec.Cryptography.KeyBlobFormat.PkixPublicKeyText));
        return (data, ed25519.Sign(key, data), pem);
    }

    [Fact]
    public void Signed_list_is_accepted_and_a_single_changed_byte_is_rejected()
    {
        var (json, sig, pem) = SignedList();
        Assert.True(ChannelFeed.Verify(json, sig, pem));
        json[200] ^= 1;
        Assert.False(ChannelFeed.Verify(json, sig, pem));
    }

    [Fact]
    public void A_signature_made_with_another_key_is_rejected()
    {
        var (json, sig, _) = SignedList();
        Assert.False(ChannelFeed.Verify(json, sig)); // Telly's own key never signed this throwaway signature
        Assert.False(ChannelFeed.Verify(json, sig, "not a key"));
    }

    [Fact]
    public void Telly_s_public_key_is_an_ed25519_key_and_matches_the_one_in_build() =>
        Assert.Equal(
            System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(Path.Combine(TestSetup.RepoRoot, "build", "channels-public-key.pem")), @"\s", ""),
            System.Text.RegularExpressions.Regex.Replace(Config.ChannelsPublicKey, @"\s", ""));
}

public class JournalTests
{
    [Fact]
    public void Writes_reads_and_counts_cuts()
    {
        var c = new Channel { Number = 13, Name = "BFMTV" };
        Journal.Write("play", "BFMTV", c);
        Journal.Write("stall", "image figée 3 s", c);
        Journal.Write("reconnect", "Le direct s'est interrompu.", c);
        var today = Journal.Read(DateTime.Today);
        Assert.Contains(today, e => e is { Kind: "stall", Channel: "13 BFMTV" });
        var (_, cuts, plays, _) = Journal.Summary(1)[0];
        Assert.True(cuts >= 2);
        Assert.True(plays >= 1);
    }
}

public class UserListsTests
{
    [Fact]
    public async Task A_list_is_kept_and_later_versions_only_add_channels()
    {
        const string v1 = "#EXTM3U\n#EXTINF:-1,Alpha\nhttps://a.example/a.m3u8\n#EXTINF:-1,Beta\nhttps://b.example/b.m3u8\n";
        const string v2 = "#EXTM3U\n#EXTINF:-1,Alpha\nhttps://a.example/a.m3u8\n#EXTINF:-1,Gamma\nhttps://c.example/c.m3u8\n";
        var (count, _) = await UserLists.AddAsync(v1);
        Assert.Equal(2, count);
        await UserLists.AddAsync(v2.Replace("Gamma", "Gamma", StringComparison.Ordinal)); // different text = different list id
        var names = UserLists.LoadChannels([]).Select(c => c.Name).ToList();
        Assert.Contains("Alpha", names); Assert.Contains("Beta", names); Assert.Contains("Gamma", names);
        Assert.All(UserLists.LoadChannels([]), c => Assert.True(c.Number >= UserLists.FirstNumber));
    }

    [Fact]
    public async Task Rejects_text_that_is_neither_file_link_nor_playlist() =>
        await Assert.ThrowsAsync<FormatException>(() => UserLists.AddAsync("bonjour"));
}

public class EpgTests
{
    [Fact]
    public async Task Finds_the_programme_on_now_and_the_next_one()
    {
        var now = DateTimeOffset.Now;
        string T(DateTimeOffset t) => t.ToString("yyyyMMddHHmmss zzz", System.Globalization.CultureInfo.InvariantCulture).Replace(":", "", StringComparison.Ordinal);
        var xml = $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <tv>
              <programme start="{T(now.AddMinutes(-30))}" stop="{T(now.AddMinutes(30))}" channel="France2.fr"><title>Journal</title><sub-title>13h</sub-title></programme>
              <programme start="{T(now.AddMinutes(30))}" stop="{T(now.AddMinutes(90))}" channel="France2.fr"><title>Météo</title></programme>
            </tv>
            """;
        var dir = Path.Combine(TestSetup.DataDir, "epg");
        Directory.CreateDirectory(dir);
        var zip = Path.Combine(dir, "xmltv_tnt.zip");
        File.Delete(zip);
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        using (var w = new StreamWriter(z.CreateEntry("xmltv_tnt.xml").Open())) w.Write(xml);
        File.SetLastWriteTimeUtc(zip, DateTime.UtcNow); // fresh: no download attempt

        await Epg.StartAsync();
        var (on, next) = Epg.For(new Channel { Id = "france2", Kind = "tv" });
        Assert.Equal("Journal", on?.Title);
        Assert.Equal("13h", on?.SubTitle);
        Assert.Equal("Météo", next?.Title);
        Assert.InRange(on!.Progress(now), 0.45, 0.55);
    }
}
