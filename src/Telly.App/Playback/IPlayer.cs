using System.Windows;

namespace Telly;

/// <summary>What to play, and how Telly asks for it.</summary>
/// <param name="Url">The stream's address.</param>
/// <param name="UserAgent">The identity to send: the source's own if it requires one, else <see cref="Net.UserAgent"/>.</param>
/// <param name="Referrer">A referrer the source requires, if any.</param>
/// <param name="MaxHeight">TV: the picture height not to exceed (<see cref="Quality"/>); null for a radio.</param>
public sealed record PlayRequest(string Url, string UserAgent, string? Referrer, int? MaxHeight);

/// <summary>
/// A playback engine behind the TV window: LibVLC (<see cref="VlcPlayer"/>) or libmpv (<see cref="MpvPlayer"/>),
/// combined by <see cref="HybridPlayer"/> (docs/adr/0011-playback-engine.md). Telly only uses what is here, so the
/// engines can be measured and swapped inside the real app (--engine). Events come from the engine's own thread.
/// </summary>
public interface IPlayer : IDisposable
{
    /// <summary>The element that shows the picture, placed in the TV window.</summary>
    FrameworkElement View { get; }

    void Play(PlayRequest request);
    void StopPlayback();
    void SetPause(bool paused);
    bool Mute { get; set; }
    int Volume { get; set; }
    bool IsPlaying { get; }

    /// <summary>The playback position, in ms: it advances while the picture moves (PlaybackHealth watches it).</summary>
    long Time { get; }

    /// <summary>The size of the picture playing, once known.</summary>
    (int Width, int Height)? PictureSize { get; }

    /// <summary>The title a radio announces (ICY "now playing"), if any.</summary>
    string? NowPlaying { get; }

    /// <summary>Saves the current picture, about <paramref name="width"/> pixels wide, for the blurred backdrops.</summary>
    bool Snapshot(string path, int width, int height);

    /// <summary>The first picture of a stream is shown.</summary>
    event Action? FirstPicture;

    /// <summary>The stream failed or ended (a live never ends on purpose).</summary>
    event Action? Failed;
}
