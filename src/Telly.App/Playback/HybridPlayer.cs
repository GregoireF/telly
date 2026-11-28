using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace Telly;

/// <summary>
/// Plays each channel with the engine that measured best for its family (<see cref="EnginePolicy"/>): LibVLC for most,
/// libmpv for France Télévisions and Dailymotion. Both views sit in the same place; only the active one shows. libmpv
/// is created on the first channel that needs it; when it is missing or cannot start, LibVLC plays everything.
/// </summary>
public sealed class HybridPlayer : IPlayer
{
    readonly VlcPlayer _vlc = new();
    MpvPlayer? _mpv;
    IPlayer _active;
    readonly Grid _views = new();
    bool _mpvBroken;

    public HybridPlayer()
    {
        _active = _vlc;
        _views.Children.Add(_vlc.View);
        _vlc.FirstPicture += () => { if (_active == _vlc) FirstPicture?.Invoke(); };
        _vlc.Failed += () => { if (_active == _vlc) Failed?.Invoke(); };
    }

    /// <summary>libmpv can be used: its LGPL DLL is there and has not failed to start.</summary>
    public bool MpvAvailable => !_mpvBroken && File.Exists(MpvPlayer.LibraryPath);

    /// <summary>The engine playing now: <see cref="EnginePolicy.Vlc"/> or <see cref="EnginePolicy.Mpv"/>.</summary>
    public string ActiveEngine => _active == _vlc ? EnginePolicy.Vlc : EnginePolicy.Mpv;

    public FrameworkElement View => _views;
    public event Action? FirstPicture;
    public event Action? Failed;

    /// <summary>Plays with <paramref name="engine"/>; the other engine is stopped and hidden.</summary>
    public void Play(PlayRequest request, string engine)
    {
        var next = engine == EnginePolicy.Mpv && MpvAvailable ? (IPlayer?)Mpv() ?? _vlc : _vlc;
        if (next != _active)
        {
            _active.StopPlayback();
            _active.View.Visibility = Visibility.Collapsed;
            _active = next;
            _active.View.Visibility = Visibility.Visible;
            _active.Volume = _volume;
            _active.Mute = _mute;
        }
        try { _active.Play(request); }
        catch (Exception ex) when (_active != _vlc && ex is InvalidOperationException or DllNotFoundException or BadImageFormatException)
        {
            // libmpv refused to start: this session plays everything on LibVLC.
            Journal.Write("engine", "libmpv indisponible, lecture par VLC : " + ex.Message);
            _mpvBroken = true;
            Play(request, EnginePolicy.Vlc);
        }
    }

    public void Play(PlayRequest request) => Play(request, EnginePolicy.Vlc);

    MpvPlayer? Mpv()
    {
        if (_mpv is not null) return _mpv;
        _mpv = new MpvPlayer();
        _mpv.View.Visibility = Visibility.Collapsed;
        _views.Children.Add(_mpv.View);
        var mpv = _mpv;
        mpv.FirstPicture += () => { if (_active == mpv) FirstPicture?.Invoke(); };
        mpv.Failed += () => { if (_active == mpv) Failed?.Invoke(); };
        return _mpv;
    }

    public void StopPlayback() => _active.StopPlayback();
    public void SetPause(bool paused) => _active.SetPause(paused);

    bool _mute;
    public bool Mute { get => _mute; set { _mute = value; _active.Mute = value; } }

    int _volume = 80;
    public int Volume { get => _volume; set { _volume = value; _active.Volume = value; } }

    public bool IsPlaying => _active.IsPlaying;
    public long Time => _active.Time;
    public (int Width, int Height)? PictureSize => _active.PictureSize;
    public string? NowPlaying => _active.NowPlaying;
    public bool Snapshot(string path, int width, int height) => _active.Snapshot(path, width, height);

    public void Dispose()
    {
        _vlc.Dispose();
        _mpv?.Dispose();
    }
}
