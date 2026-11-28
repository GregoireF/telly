using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using Microsoft.Web.WebView2.Core;

namespace Telly;

public partial class MainWindow
{
    // ---------- Input ----------


    /// <summary>The letter or digit a key types, if any (top row and numeric keypad).</summary>
    static char? CodeChar(Key key) => key switch
    {
        >= Key.A and <= Key.Z => (char)('A' + (key - Key.A)),
        >= Key.D0 and <= Key.D9 => (char)('0' + (key - Key.D0)),
        >= Key.NumPad0 and <= Key.NumPad9 => (char)('0' + (key - Key.NumPad0)),
        _ => null,
    };

    /// <summary>
    /// Aide à distance: the 6 boxes take the code read by the relative on the phone (typed or pasted), and nothing
    /// typed here zaps, mutes (M), opens Réglages (R) or imports a pasted text. A full code opens Quick Assist and
    /// Telly writes it there. Returns false for the keys the screen itself handles (Échap, Retour à la télé…).
    /// </summary>
    bool HandleHelpKey(Key key)
    {
        var code = _overlay.HelpCode;
        if (key == Key.V && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            code = AssistCode.FromPaste(Clipboard.ContainsText() ? Clipboard.GetText() : "");
        else if (key == Key.Back && code.Length > 0) code = AssistCode.Back(code);
        else if (key == Key.Enter) { OpenHelp(code); return true; }
        else if (CodeChar(key) is { } c && !Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) code = AssistCode.Add(code, c);
        else return false;
        _overlay.SetHelpCode(code);
        if (AssistCode.IsComplete(code)) _codeReady.Start(); // a short pause so the 6th box is seen filled
        else _codeReady.Stop();
        return true;
    }

    readonly DispatcherTimer _codeReady = new() { Interval = TimeSpan.FromMilliseconds(900) };

    bool HandleKey(Key key)
    {
        // "Appuyez sur une touche pour choisir une autre chaîne": any key leaves the Démarrage screen for the Accueil.
        _lastInput = DateTime.UtcNow;
        if (_overlay.SplashVisible) { _overlay.HideSplash(); _overlay.ShowHome(); return true; }
        if (_overlay.DialogOpen) return _overlay.HandleKey(key);
        if (_overlay.Mode == UiMode.Help && HandleHelpKey(key)) return true;
        // Guide: letters type a search for a show (OverlayWindow.Guide.cs), they never mute, zap or open the Réglages.
        if (_overlay.Mode == UiMode.Guide && !Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && _overlay.HandleGuideTyping(key)) return true;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            switch (key)
            {
                case Key.V: // paste a link or a whole playlist
                    if (Clipboard.ContainsFileDropList()) foreach (var f in Clipboard.GetFileDropList()) _ = ImportAsync(f!);
                    else if (Clipboard.ContainsText()) _ = ImportAsync(Clipboard.GetText());
                    return true;
                case Key.O: OpenPlaylistDialog(); return true;
                case Key.S: ExportTv(); return true;
                case Key.Delete when Keyboard.Modifiers.HasFlag(ModifierKeys.Shift): RemoveImports(); return true;
            }
        }
        switch (key)
        {
            case >= Key.D0 and <= Key.D9: AddDigit((char)('0' + (key - Key.D0))); return true;
            case >= Key.NumPad0 and <= Key.NumPad9: AddDigit((char)('0' + (key - Key.NumPad0))); return true;
            case Key.Enter when _digits.Length > 0: _digitTimer.Stop(); GoToNumber(_digits); return true;
            case Key.Add or Key.OemPlus: SetVolume(_volume + 10); return true;
            case Key.Subtract or Key.OemMinus: SetVolume(_volume - 10); return true;
            case Key.M: _player.Mute = !_player.Mute; _overlay.ShowVolume(_volume, _player.Mute); return true;
            case Key.F1 when _overlay.Mode != UiMode.Help: _overlay.ShowHelpScreen(); return true;
            case Key.D when Keyboard.Modifiers.HasFlag(ModifierKeys.Control | ModifierKeys.Shift): OpenDiagnostic(); return true;
            case Key.R: OpenSettings(); return true;
            case Key.Escape when _overlay.Mode == UiMode.Home:
                // On the Accueil: "Fermer Telly ?" with "Continuer à regarder" as the default answer.
                _overlay.ShowQuit(_current);
                return true;
        }
        return _overlay.HandleKey(key);
    }

    int _volume = Math.Clamp(Prefs.Current.StartVolume, 0, 100); // 0–100 as on the gauge (VLC 100 = normal, no amplification)

    void SetVolume(int v)
    {
        _volume = Math.Clamp(v, 0, 100);
        _player.Volume = _volume;
        if (_player.Mute && v > 0) _player.Mute = false;
        _overlay.ShowVolume(_volume, _player.Mute);
    }

    /// <summary>
    /// Number entry: shows what the digits lead to, then opens it. Short wait when no longer number is possible,
    /// longer when another digit could follow (1 → 13 … 18). OK opens at once.
    /// </summary>
    void AddDigit(char d)
    {
        _digits += d;
        _digitTimer.Stop();
        var m = NumberEntry.Match(_channels, _digits);
        _digitTimer.Interval = m.Wait;
        _overlay.ShowNumberEntry(_digits, m.Exact, [.. m.Longer], m.Wait);
        _digitTimer.Start();
    }

    void GoToNumber(string digits)
    {
        _digits = "";
        _overlay.EndNumberEntry();
        if (NumberEntry.Resolve(_channels, digits) is not Channel c) return;
        if (_overlay.Mode == UiMode.Bandeau) _overlay.HideAll(); // the strip only showed the digits: the zapping card takes over
        Play(c);
    }

    void MouseWatch()
    {
        if (!GetCursorPos(out var p)) return;
        // A real move only (≥ 12 px), not a hand resting on the mouse.
        if (Math.Abs(p.X - _lastCursor.X) + Math.Abs(p.Y - _lastCursor.Y) < 12) return;
        var first = _lastCursor.X == 0 && _lastCursor.Y == 0;
        _lastCursor = p;
        _lastInput = DateTime.UtcNow;
        // The mouse brings the strip up only over the live picture. On the Accueil, Radio, Guide, Aide, a dialog,
        // or when another Telly window (Réglages…) is in front, it must never pull the viewer back to the live.
        if (!first && IsActive && !_overlay.DialogOpen && _overlay.Mode is UiMode.Watching or UiMode.Bandeau)
            _overlay.ShowBandeau();
    }
}
