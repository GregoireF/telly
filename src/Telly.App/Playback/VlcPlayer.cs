using System.Windows;
using LibVLCSharp.Shared;
using LibVLCSharp.WPF;

namespace Telly;

/// <summary>Playback with LibVLC 3 (LibVLCSharp), Telly's engine.</summary>
public sealed class VlcPlayer : IPlayer
{
    readonly LibVLC _vlc = new(
        "--network-caching=4000",      // 4 s buffer: absorbs Wi-Fi hiccups
        "--http-reconnect",            // VLC-level reconnect for HTTP streams
        "--avcodec-hw=any",            // hardware decoding when available
        "--no-video-title-show",
        // The blurred backdrops come from silent snapshots: VLC must not show its thumbnail box nor the file's path
        // on the picture.
        "--no-snapshot-preview",
        "--no-osd",
        // Smoother enlargement of small sources: the graphics card's super resolution when it has one (NVIDIA RTX,
        // Intel), else its video processor; VLC falls back to the usual linear scaling on its own.
        "--d3d11-upscale-mode=super");
    readonly MediaPlayer _player;
    readonly VideoView _view = new() { Background = System.Windows.Media.Brushes.Black };

    public VlcPlayer()
    {
        _player = new MediaPlayer(_vlc) { EnableHardwareDecoding = true, EnableKeyInput = false, EnableMouseInput = false };
        // LibVLC appends " LibVLC/x" to this global identity, which some CDNs refuse: every stream also gets the exact
        // one (Play).
        _vlc.SetUserAgent("Telly", Net.UserAgent);
        if (Environment.GetEnvironmentVariable("TELLY_VLC_LOG") is { Length: > 0 } logPath)
        {
            var log = new System.IO.StreamWriter(logPath, append: false) { AutoFlush = true };
            _vlc.Log += (_, e) => { if (e.Level >= LogLevel.Warning) lock (log) log.WriteLine($"{e.Level} {e.Module}: {e.Message}"); };
        }
        _view.MediaPlayer = _player;
        // VLC says "Playing" even when no picture ever comes: success is judged by the position moving
        // (PlaybackHealth), and VLC's Buffering events are not used (live HLS raises them all the time).
        _player.EncounteredError += (_, _) => Failed?.Invoke();
        _player.EndReached += (_, _) => Failed?.Invoke();
        _player.Vout += (_, e) => { if (e.Count > 0) FirstPicture?.Invoke(); };
    }

    public FrameworkElement View => _view;
    public event Action? FirstPicture;
    public event Action? Failed;

    public void Play(PlayRequest request)
    {
        using var media = new Media(_vlc, new Uri(request.Url));
        media.AddOption(":http-user-agent=" + request.UserAgent);
        if (request.Referrer is not null) media.AddOption(":http-referrer=" + request.Referrer);
        if (request.MaxHeight is { } cap)
        {
            // Straight to the best variant under the ceiling (VLC's default logic starts at the lowest and climbs).
            media.AddOption(":adaptive-logic=highest");
            media.AddOption($":adaptive-maxheight={cap}");
        }
        _player.Play(media);
    }

    public void StopPlayback() => _player.Stop();
    public void SetPause(bool paused) => _player.SetPause(paused);
    public bool Mute { get => _player.Mute; set => _player.Mute = value; }
    public int Volume { get => _player.Volume; set => _player.Volume = value; }
    public bool IsPlaying => _player.IsPlaying;
    public long Time => _player.Time;

    public (int Width, int Height)? PictureSize
    {
        get
        {
            uint w = 0, h = 0;
            return _player.Size(0, ref w, ref h) && h > 0 ? ((int)w, (int)h) : null;
        }
    }

    public string? NowPlaying => _player.Media?.Meta(MetadataType.NowPlaying);

    public bool Snapshot(string path, int width, int height) => _player.TakeSnapshot(0, path, (uint)width, (uint)height);

    public void Dispose()
    {
        _player.Stop();
        _player.Dispose();
        _vlc.Dispose();
    }
}
