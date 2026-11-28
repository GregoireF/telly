namespace Telly;

/// <summary>
/// Which playback engine plays a channel (docs/adr/0011-playback-engine.md). Measured in Telly on 78 channels:
/// libmpv starts France Télévisions' lives (AES and server-side ads) twice as fast and plays Dailymotion's in 1080p,
/// CMAF included; LibVLC zaps 1 to 2 s faster on every other source. So each family gets the engine that won it.
/// </summary>
public static class EnginePolicy
{
    public const string Vlc = "vlc", Mpv = "mpv";

    /// <param name="c">The channel to play.</param>
    /// <param name="preference"><c>auto</c> (by family), or <c>vlc</c> / <c>mpv</c> to force one (<c>--engine</c>).</param>
    /// <param name="mpvAvailable">False when libmpv could not be found or started: everything goes to LibVLC.</param>
    public static string For(Channel c, string preference, bool mpvAvailable) =>
        !mpvAvailable || preference == Vlc ? Vlc
        : preference == Mpv || c.Type is "francetv" or "dailymotion" ? Mpv
        : Vlc;
}
