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
    // ---------- Web (Dailymotion official player, official pages) ----------

    async Task InitWebAsync()
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, Settings.WebViewDataDir,
                new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));
            await Web.EnsureCoreWebView2Async(env);
            var core = Web.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDevToolsEnabled = Debugger.IsAttached;
            core.NewWindowRequested += (_, e) => { e.Handled = true; core.Navigate(e.Uri); }; // no pop-ups
            core.ProcessFailed += (_, _) => Dispatcher.BeginInvoke(() => ScheduleRetry("Le lecteur a planté."));
            core.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess && Web.Visibility == Visibility.Visible) ScheduleRetry("La page ne répond pas.");
                // Only a real page counts (VLC channels navigate the hidden web view to about:blank).
                else if (e.IsSuccess && Web.Visibility == Visibility.Visible) { _health.SetFailures(0); _overlay.ShowMessage(null); _overlay.HideReconnect(); _overlay.HideSplash(); _overlay.SetPreviewReady(true, _current); }
            };
            await core.AddScriptToExecuteOnDocumentCreatedAsync(
                System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "TvMode.js")));
            // Keys pressed inside web pages are forwarded so zapping works everywhere.
            await core.AddScriptToExecuteOnDocumentCreatedAsync("""
                window.addEventListener('keydown', e => {
                  const k = e.key;
                  if (/^[0-9]$/.test(k) || ['ArrowLeft','ArrowRight','ArrowUp','ArrowDown','PageUp','PageDown',
                      'Escape','F1',' ','m','M','+','-','Enter','Backspace','f','F','r','R'].includes(k)) {
                    e.preventDefault(); e.stopPropagation();
                    window.chrome.webview.postMessage('key:' + k);
                  }
                }, true);
                """);
            core.WebMessageReceived += (_, e) =>
            {
                var msg = e.TryGetWebMessageAsString();
                if (msg?.StartsWith("key:", StringComparison.Ordinal) == true) HandleKey(MapJsKey(msg[4..]));
            };
            _webReady = true;
        }
        catch (Exception ex)
        {
            _overlay.ShowMessage("Composant web manquant (WebView2).\n" + ex.Message);
        }
    }

    static Key MapJsKey(string k) => k switch
    {
        "ArrowLeft" => Key.Left,
        "ArrowRight" => Key.Right,
        "ArrowUp" => Key.Up,
        "ArrowDown" => Key.Down,
        "PageUp" => Key.PageUp,
        "PageDown" => Key.PageDown,
        "Escape" => Key.Escape,
        "F1" => Key.F1,
        "Enter" => Key.Enter,
        "Backspace" => Key.Back,
        "f" or "F" => Key.F,
        "r" or "R" => Key.R,
        " " => Key.Space,
        "m" or "M" => Key.M,
        "+" => Key.Add,
        "-" => Key.Subtract,
        _ when k.Length == 1 && char.IsDigit(k[0]) => Key.D0 + (k[0] - '0'),
        _ => Key.None
    };
}
