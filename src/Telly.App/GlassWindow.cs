using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Telly;

/// <summary>
/// Real frosted glass over the live picture. WPF cannot blur the VLC surface it sits on (airspace), so the
/// frosted panel is its own borderless window asking Windows' compositor (DWM) for an acrylic backdrop: DWM blurs
/// whatever is behind it, the video included. It sits between the TV window and the overlay
/// (owner chain: MainWindow → GlassWindow → OverlayWindow), and the overlay draws the content on top.
/// Not available (very old Windows, transparency effects turned off): falls back to a dark plain fill.
/// </summary>
public sealed class GlassWindow : Window
{
    public GlassWindow()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        IsHitTestVisible = false;
        Background = Brushes.Transparent;
        Left = -10000; Top = -10000; Width = 10; Height = 10;
        SourceInitialized += (_, _) => EnableAcrylic();
        // Never keep the keyboard: hand it straight back to the TV window.
        Activated += (_, _) => Dispatcher.BeginInvoke(() => { if (Owner is { WindowState: not WindowState.Minimized }) Owner.Activate(); });
    }

    /// <summary>Places the frosted area at a screen rectangle (device-independent pixels), or hides it with null.</summary>
    public void Place(Rect? r, double radius = 0)
    {
        if (r is not Rect rect || rect.Width < 1 || rect.Height < 1) { Left = -10000; Top = -10000; Width = 10; Height = 10; return; }
        Left = rect.Left; Top = rect.Top; Width = rect.Width; Height = rect.Height;
        // Rounded panes (dialog card, toast): clip the window itself so the blur follows the card's corners.
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        int w = (int)Math.Round(rect.Width * dpi.DpiScaleX), h = (int)Math.Round(rect.Height * dpi.DpiScaleY), d = (int)Math.Round(radius * 2 * dpi.DpiScaleX);
        _ = SetWindowRgn(hwnd, d > 0 ? CreateRoundRectRgn(0, 0, w + 1, h + 1, d, d) : IntPtr.Zero, true);
    }

    [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr hwnd, IntPtr rgn, bool redraw);

    void EnableAcrylic()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (HwndSource.FromHwnd(hwnd) is { CompositionTarget: { } ct }) ct.BackgroundColor = Colors.Transparent;
        int dark = 1; _ = DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));        // immersive dark mode
        int corner = 1; _ = DwmSetWindowAttribute(hwnd, 33, ref corner, sizeof(int));    // square corners (full-width strip)
        // Acrylic blur-behind with a dark tint (AABBGGRR). Works for windows that are never active, unlike Mica.
        var accent = new AccentPolicy { AccentState = 4, AccentFlags = 2, GradientColor = unchecked((int)0x7A0C0908) };
        if (!SetAccent(hwnd, accent))
        {
            accent.AccentState = 3; // plain blur-behind (older Windows 10)
            if (!SetAccent(hwnd, accent)) Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x08, 0x09, 0x0C));
        }
    }

    static bool SetAccent(IntPtr hwnd, AccentPolicy accent)
    {
        int size = Marshal.SizeOf(accent);
        var ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(accent, ptr, false);
            var data = new WindowCompositionAttributeData { Attribute = 19 /* WCA_ACCENT_POLICY */, Data = ptr, SizeOfData = size };
            return SetWindowCompositionAttribute(hwnd, ref data) != 0;
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException) { return false; } // no acrylic on this Windows: plain dark panels
        finally { Marshal.FreeHGlobal(ptr); }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct AccentPolicy { public int AccentState, AccentFlags, GradientColor, AnimationId; }

    [StructLayout(LayoutKind.Sequential)]
    struct WindowCompositionAttributeData { public int Attribute; public IntPtr Data; public int SizeOfData; }

    [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
}
