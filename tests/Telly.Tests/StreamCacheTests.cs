namespace Telly.Tests;

public class StreamCacheTests
{
    const string Tf1 = "https://mediainfo.tf1.fr/mediainfocombo/";
    const string Answer = """{"delivery":{"code":200,"format":"dash","url":"https://tf1/live.mpd"}}""";
    static readonly Channel Lci = new() { Id = "lci", Number = 15, Type = "tf1", Url = "L_LCI" };

    DateTime _now = new(2026, 11, 27, 20, 0, 0, DateTimeKind.Utc);
    StreamCache Cache() => new(TimeSpan.FromSeconds(90), () => _now);

    [Fact]
    public async Task A_second_zap_within_its_lifetime_needs_no_api_call()
    {
        using var net = new FakeNet().On(Tf1, Answer);
        using var cache = Cache();
        Assert.False((await cache.GetAsync(Lci, 0)).Cached);
        _now = _now.AddSeconds(60);
        var (source, cached) = await cache.GetAsync(Lci, 0);
        Assert.True(cached);
        Assert.Equal("https://tf1/live.mpd", source.Url);
        Assert.Single(net.Calls);
    }

    [Fact]
    public async Task An_expired_address_is_asked_again()
    {
        using var net = new FakeNet().On(Tf1, Answer);
        using var cache = Cache();
        await cache.GetAsync(Lci, 0);
        _now = _now.AddSeconds(91);
        Assert.False((await cache.GetAsync(Lci, 0)).Cached);
        Assert.Equal(2, net.Calls.Count);
    }

    [Fact]
    public async Task A_retry_after_a_failure_always_asks_for_a_fresh_address()
    {
        using var net = new FakeNet().On(Tf1, Answer);
        using var cache = Cache();
        await cache.GetAsync(Lci, 0);
        Assert.False((await cache.GetAsync(Lci, 1)).Cached);
        Assert.Equal(2, net.Calls.Count);
    }

    [Fact]
    public async Task A_forgotten_address_is_asked_again()
    {
        using var net = new FakeNet().On(Tf1, Answer);
        using var cache = Cache();
        await cache.GetAsync(Lci, 0);
        cache.Forget("lci");
        Assert.False((await cache.GetAsync(Lci, 0)).Cached);
    }

    [Fact]
    public async Task Direct_streams_are_never_kept()
    {
        using var cache = Cache();
        var hls = new Channel { Id = "x", Type = "hls", Url = "https://a/x.m3u8" };
        await cache.GetAsync(hls, 0);
        Assert.False((await cache.GetAsync(hls, 0)).Cached);
    }

    [Fact]
    public async Task Prefetch_prepares_the_neighbours_in_the_background()
    {
        using var net = new FakeNet().On(Tf1, Answer);
        using var cache = Cache();
        cache.Prefetch([Lci, new Channel { Id = "x", Type = "hls", Url = "https://a/x.m3u8" }]);
        for (var i = 0; i < 50 && net.Calls.Count == 0; i++) await Task.Delay(20);
        await Task.Delay(50);
        Assert.True((await cache.GetAsync(Lci, 0)).Cached);
        Assert.Single(net.Calls); // the direct stream needed no call
    }

    [Fact]
    public void The_neighbours_are_the_next_and_previous_channels_of_the_row_wrapping_round()
    {
        List<Channel> row = [TestSetup.Tv("a", 1), TestSetup.Tv("b", 2), TestSetup.Tv("c", 3)];
        Assert.Equal(["b", "c"], StreamCache.Neighbours(row, row[0]).Select(c => c.Id));
        Assert.Equal(["a", "b"], StreamCache.Neighbours(row, row[2]).Select(c => c.Id));
        Assert.Equal(["b"], StreamCache.Neighbours(row[..2], row[0]).Select(c => c.Id));
        Assert.Empty(StreamCache.Neighbours(row, TestSetup.Tv("z", 9)));
    }
}
