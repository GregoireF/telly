namespace Telly.Tests;

public class EnginePolicyTests
{
    static Channel Of(string type) => new() { Id = type, Type = type, Url = "x" };

    [Theory]
    [InlineData("francetv", "mpv")]    // AES + server-side ads: 2 s instead of 4–6 s
    [InlineData("dailymotion", "mpv")] // CMAF and 1080p
    [InlineData("hls", "vlc")]         // FAST, Pluto, SFR, Akamai: 1–2 s faster on LibVLC
    [InlineData("tf1", "vlc")]
    [InlineData("arte", "vlc")]
    [InlineData("audio", "vlc")]
    public void Each_family_gets_the_engine_that_measured_better(string type, string engine) =>
        Assert.Equal(engine, EnginePolicy.For(Of(type), "auto", mpvAvailable: true));

    [Theory]
    [InlineData("vlc", "francetv", "vlc")]
    [InlineData("mpv", "hls", "mpv")]
    public void The_engine_option_forces_one_engine(string preference, string type, string engine) =>
        Assert.Equal(engine, EnginePolicy.For(Of(type), preference, mpvAvailable: true));

    [Theory]
    [InlineData("auto")]
    [InlineData("mpv")]
    public void Without_libmpv_everything_plays_on_libvlc(string preference) =>
        Assert.Equal("vlc", EnginePolicy.For(Of("francetv"), preference, mpvAvailable: false));
}
