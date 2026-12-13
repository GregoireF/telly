using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;

namespace Telly;

/// <summary>
/// Playback with libmpv, for France Télévisions and Dailymotion (<see cref="EnginePolicy"/>). It must be the
/// LGPL build of libmpv (zhongfly/mpv-winbuild « mpv-dev-lgpl »), so Telly stays Apache-2.0. The 100 MB DLL is not in the
/// repository: it is loaded from <c>TELLY_LIBMPV</c>, else from next to Telly.exe. The picture is drawn in a native
/// child window, like LibVLC's, under the overlay windows.
/// </summary>
public sealed class MpvPlayer : IPlayer
{
    readonly MpvView _view = new();
    nint _mpv;
    Thread? _events;
    volatile bool _closing, _waitingForPicture;
    bool _mute;
    int _volume = 80;

    static MpvPlayer() => NativeLibrary.SetDllImportResolver(typeof(MpvPlayer).Assembly, Resolve);

    /// <summary>Where the LGPL libmpv-2.dll is: <c>TELLY_LIBMPV</c>, else next to Telly.exe.</summary>
    public static string LibraryPath => Environment.GetEnvironmentVariable("TELLY_LIBMPV") is { Length: > 0 } custom ? custom : Path.Combine(AppContext.BaseDirectory, "libmpv-2.dll");

    static nint Resolve(string name, Assembly assembly, DllImportSearchPath? path) => name == Lib ? NativeLibrary.Load(LibraryPath) : 0;

    public FrameworkElement View => _view;
    public event Action? FirstPicture;
    public event Action? Failed;

    /// <summary>Created on the first play: libmpv needs the window that shows the picture, which exists only once shown.</summary>
    void EnsureStarted()
    {
        if (_mpv != 0) return;
        _mpv = mpv_create();
        if (_mpv == 0) throw new InvalidOperationException("libmpv could not start");
        (string Name, string Value)[] options =
        [
            ("wid", _view.Handle.ToInt64().ToString(CultureInfo.InvariantCulture)),
            ("vo", "gpu-next"), ("gpu-api", "d3d11"), ("hwdec", "auto-safe"),
            ("user-agent", Net.UserAgent), ("ytdl", "no"), ("idle", "yes"), ("keep-open", "no"), ("cache", "yes"),
            // Telly draws everything itself and gets every key: no mpv controls, messages or key handling.
            ("input-default-bindings", "no"), ("input-vo-keyboard", "no"), ("osc", "no"), ("osd-level", "0"),
            ("cursor-autohide", "no"), ("audio-display", "no"), ("terminal", "no"), ("msg-level", "all=warn"),
            ("volume", _volume.ToString(CultureInfo.InvariantCulture)),
        ];
        foreach (var (name, value) in options) Check(mpv_set_option_string(_mpv, Utf8(name), Utf8(value)), name);
        // Trial hook: TELLY_MPV_OPTIONS="name=value;name=value" adds or overrides options, to tune without rebuilding.
        foreach (var pair in (Environment.GetEnvironmentVariable("TELLY_MPV_OPTIONS") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            if (pair.Split('=', 2) is [var name, var value]) Check(mpv_set_option_string(_mpv, Utf8(name.Trim()), Utf8(value.Trim())), name);
        Check(mpv_initialize(_mpv), "initialize");
        _events = new Thread(EventLoop) { IsBackground = true, Name = "mpv events" };
        _events.Start();
    }

    public void Play(PlayRequest request)
    {
        EnsureStarted();
        Set("user-agent", request.UserAgent);
        Set("referrer", request.Referrer ?? "");
        // mpv picks one HLS variant when the stream opens, by bandwidth: the height ceiling becomes a bitrate ceiling.
        Set("hls-bitrate", request.MaxHeight switch
        {
            null or >= 1080 => "max",
            >= 720 => "3500000",
            >= 540 => "2000000",
            >= 360 => "1000000",
            _ => "600000",
        });
        _waitingForPicture = true;
        Command("loadfile", request.Url, "replace");
    }

    public void StopPlayback() { if (_mpv != 0) Command("stop"); }
    public void SetPause(bool paused) => Set("pause", paused ? "yes" : "no");
    public bool Mute { get => _mute; set { _mute = value; Set("mute", value ? "yes" : "no"); } }
    public int Volume { get => _volume; set { _volume = value; Set("volume", value.ToString(CultureInfo.InvariantCulture)); } }
    public bool IsPlaying => Get("core-idle") == "no";

    public long Time => double.TryParse(Get("time-pos"), NumberStyles.Float, CultureInfo.InvariantCulture, out var s) ? (long)(s * 1000) : 0;

    public (int Width, int Height)? PictureSize =>
        int.TryParse(Get("video-params/w"), out var w) && int.TryParse(Get("video-params/h"), out var h) && h > 0 ? (w, h) : null;

    public string? NowPlaying => Get("metadata/by-key/icy-title");

    public bool Snapshot(string path, int width, int height) => _mpv != 0 && Command("screenshot-to-file", path, "video") >= 0;

    // ---------- Events, on libmpv's own thread ----------

    const int EventShutdown = 1, EventEndFile = 7, EventPlaybackRestart = 21;
    const int EndEof = 0, EndError = 4;

    void EventLoop()
    {
        while (!_closing)
        {
            var e = Marshal.PtrToStructure<MpvEvent>(mpv_wait_event(_mpv, 0.5));
            switch (e.EventId)
            {
                case EventShutdown: return;
                case EventPlaybackRestart when _waitingForPicture:
                    _waitingForPicture = false;
                    FirstPicture?.Invoke();
                    break;
                // A live never ends on purpose; a file replaced by the next zap ends with "stop" and is ignored.
                case EventEndFile when e.Data != 0 && Marshal.ReadInt32(e.Data) is EndEof or EndError:
                    Failed?.Invoke();
                    break;
            }
        }
    }

    // ---------- libmpv's C API ----------

    // A property libmpv refuses (an unknown name, a value out of range) only keeps the previous one: never fatal.
    void Set(string name, string value) { if (_mpv != 0) _ = mpv_set_property_string(_mpv, Utf8(name), Utf8(value)); }

    string? Get(string name)
    {
        if (_mpv == 0) return null;
        var p = mpv_get_property_string(_mpv, Utf8(name));
        if (p == 0) return null;
        try { return Marshal.PtrToStringUTF8(p); }
        finally { mpv_free(p); }
    }

    int Command(params string[] args)
    {
        var items = args.Select(Marshal.StringToCoTaskMemUTF8).Append(0).ToArray();
        try { return mpv_command(_mpv, items); }
        finally { foreach (var p in items) if (p != 0) Marshal.FreeCoTaskMem(p); }
    }

    static byte[] Utf8(string s) => Encoding.UTF8.GetBytes(s + "\0");

    static void Check(int code, string what) { if (code < 0) throw new InvalidOperationException($"libmpv {what}: error {code}"); }

    public void Dispose()
    {
        _closing = true;
        if (_mpv != 0)
        {
            mpv_wakeup(_mpv);
            _events?.Join(TimeSpan.FromSeconds(2));
            mpv_terminate_destroy(_mpv);
            _mpv = 0;
        }
        _view.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MpvEvent { public int EventId; public int Error; public ulong ReplyUserdata; public nint Data; }

    const string Lib = "libmpv-2";
    [DllImport(Lib)] static extern nint mpv_create();
    [DllImport(Lib)] static extern int mpv_initialize(nint ctx);
    [DllImport(Lib)] static extern void mpv_terminate_destroy(nint ctx);
    [DllImport(Lib)] static extern void mpv_wakeup(nint ctx);
    [DllImport(Lib)] static extern nint mpv_wait_event(nint ctx, double timeout);
    [DllImport(Lib)] static extern int mpv_command(nint ctx, nint[] args);
    [DllImport(Lib)] static extern void mpv_free(nint data);
    [DllImport(Lib)] static extern int mpv_set_option_string(nint ctx, byte[] name, byte[] value);
    [DllImport(Lib)] static extern int mpv_set_property_string(nint ctx, byte[] name, byte[] value);
    [DllImport(Lib)] static extern nint mpv_get_property_string(nint ctx, byte[] name);
}

/// <summary>A plain native child window for libmpv to draw into (WPF cannot host a native surface otherwise).</summary>
sealed class MpvView : HwndHost
{
    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        const int WsChild = 0x40000000, WsVisible = 0x10000000, WsClipChildren = 0x02000000;
        var hwnd = CreateWindowEx(0, "static", "", WsChild | WsVisible | WsClipChildren, 0, 0, 1, 1, hwndParent.Handle, 0, 0, 0);
        return new HandleRef(this, hwnd);
    }

    protected override void DestroyWindowCore(HandleRef hwnd) => DestroyWindow(hwnd.Handle);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint CreateWindowEx(int exStyle, string className, string windowName, int style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool DestroyWindow(nint hwnd);
}
