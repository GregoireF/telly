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
    // ---------- User playlists (import / share) ----------

    static List<Channel> LoadAll()
    {
        var list = ChannelStore.Load();
        list.AddRange(UserLists.LoadChannels(list));
        return list;
    }

    void Reload()
    {
        var fresh = LoadAll();
        _channels.Clear();
        _channels.AddRange(fresh);
        _overlay.SetChannels(_channels);
    }

    readonly DispatcherTimer _clearMessage = new() { Interval = TimeSpan.FromSeconds(6) };

    void Flash(string text)
    {
        _overlay.ShowMessage(text);
        _clearMessage.Stop();
        _clearMessage.Tick -= ClearMessage; _clearMessage.Tick += ClearMessage;
        _clearMessage.Start();
    }
    void ClearMessage(object? s, EventArgs e) { _clearMessage.Stop(); _overlay.ShowMessage(null); }

    async Task ImportAsync(string input)
    {
        _overlay.ShowMessage("Ajout de la liste…");
        try
        {
            var before = _channels.Count;
            var (count, name) = await UserLists.AddAsync(input);
            Reload();
            var first = _channels.Skip(before).FirstOrDefault();
            Flash($"{count} chaînes ajoutées\n« {name} »" + (first is null ? "" : $"\nà partir du n° {first.Number}"));
        }
        catch (Exception ex) { Flash("Impossible d'ajouter cette liste.\n" + ex.Message); }
    }

    /// <summary>"+ Lien" button: one big box, already filled with the link copied before, one click on Ajouter.</summary>
    /// <summary>Réglages (R / gear). Afterwards: apply what changed, or carry out what the viewer asked for.</summary>
    void OpenSettings(string? section = null)
    {
        _ = RefreshBackdropSnapshotAsync(); // fresh blurred background for the settings screen
        var w = new SettingsWindow(_channels, section) { Owner = this, Topmost = true };
        w.ShowDialog();
        if (w.NeedsRestart) { Restart(); return; }
        if (w.ListsChanged) Reload();
        _overlay.SetChannels(_channels); // text size, hidden channels, order, background
        _overlay.RefreshWeather();
        _ = RefreshBackdropAsync();
        switch (w.Action)
        {
            case SettingsAction.ManageChannels:
                new ChannelsWindow(_channels) { Owner = this, Topmost = true }.ShowDialog();
                _overlay.SetChannels(_channels);
                break;
            case SettingsAction.FranceTvLogin:
                // The official france.tv page in the built-in web player, full screen: the viewer signs in once, cookies stay.
                _overlay.HideAll();
                if (_channels.FirstOrDefault(c => c.Id == "france2") is Channel f2) { _current = f2; _overlay.SetCurrent(f2); }
                ShowPage("https://www.france.tv/france-2/direct.html");
                break;
            case SettingsAction.RerunSetup:
                new SetupWindow(ChannelStore.Load()) { Owner = this, Topmost = true }.ShowDialog();
                _overlay.SetChannels(_channels);
                _overlay.RefreshWeather();
                break;
            case SettingsAction.Help: OpenHelp(); break;
            case SettingsAction.Uninstall: _overlay.ShowUninstall(); break;
        }
        Activate(); Focus();
    }

    /// <summary>Saves a small snapshot of the live picture for the settings backgrounds (best effort).</summary>
    async Task RefreshBackdropSnapshotAsync()
    {
        if (!_current.UsesVlc || _current.Kind == "radio" || !_player.IsPlaying) return;
        _player.Snapshot(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "telly-backdrop.jpg"), 320, 180);
        await Task.Delay(300);
    }

    void AskForLink()
    {
        var copied = Clipboard.ContainsText() ? Clipboard.GetText().Trim() : "";
        var box = new System.Windows.Controls.TextBox
        {
            Text = copied.Contains("://") || copied.StartsWith("#EXTM3U", StringComparison.Ordinal) ? copied : "",
            FontSize = 30,
            Padding = new Thickness(12),
            Margin = new Thickness(0, 16, 0, 24),
            AcceptsReturn = false,
            TextWrapping = TextWrapping.NoWrap,
            MaxLines = 1,
        };
        var ok = new System.Windows.Controls.Button { Content = "Ajouter", FontSize = 30, FontWeight = FontWeights.Bold, Padding = new Thickness(40, 12, 40, 12), IsDefault = true, Background = (System.Windows.Media.Brush)FindResource("Accent") };
        var cancel = new System.Windows.Controls.Button { Content = "Annuler", FontSize = 30, Padding = new Thickness(40, 12, 40, 12), Margin = new Thickness(16, 0, 0, 0), IsCancel = true };
        var buttons = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);
        var panel = new System.Windows.Controls.StackPanel { Margin = new Thickness(32) };
        panel.Children.Add(new System.Windows.Controls.TextBlock { Text = "Collez le lien de la liste ou de la chaîne :", FontSize = 30, FontWeight = FontWeights.SemiBold });
        panel.Children.Add(box);
        panel.Children.Add(buttons);
        var dlg = new Window
        {
            Owner = this,
            Title = "Ajouter un lien",
            Content = panel,
            Width = 1000,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Topmost = true,
        };
        ok.Click += (_, _) => dlg.DialogResult = true;
        dlg.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        if (dlg.ShowDialog() == true && box.Text.Trim().Length > 0) _ = ImportAsync(box.Text);
        Activate();
    }

    void OpenPlaylistDialog()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Ajouter une liste de chaînes",
            Filter = "Listes de chaînes (*.m3u;*.m3u8)|*.m3u;*.m3u8|Tous les fichiers|*.*",
            Multiselect = true,
        };
        if (dlg.ShowDialog(this) == true) foreach (var f in dlg.FileNames) _ = ImportAsync(f);
    }

    void ExportTv()
    {
        var path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Ma TV Telly.m3u");
        try { UserLists.Export(_channels, path); Flash("Votre TV est enregistrée sur le Bureau :\n« Ma TV Telly.m3u »\nGlissez ce fichier sur un autre Telly."); }
        catch (Exception ex) { Flash("Enregistrement impossible.\n" + ex.Message); }
    }

    void RemoveImports()
    {
        if (System.Windows.MessageBox.Show(this, "Retirer toutes les listes ajoutées ?\nLes chaînes de Telly restent.", "Telly",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        UserLists.RemoveAll();
        Reload();
        if (!_channels.Any(c => c.Id == _current.Id)) Play(_channels[0]);
        Flash("Listes ajoutées retirées.");
    }

    /// <summary>Opens Quick Assist; with a full code typed in the 6 boxes, Telly also writes it there and sends it.</summary>
    void OpenHelp(string code)
    {
        _codeReady.Stop();
        OpenHelp();
        if (!AssistCode.IsComplete(code)) return;
        _overlay.SetHelpNote("Telly inscrit le code dans Assistance rapide…");
        Task.Run(() => QuickAssistBridge.EnterCode(code, TimeSpan.FromSeconds(20))).ContinueWith(t => Dispatcher.Invoke(() =>
        {
            var result = t.IsCompletedSuccessfully ? t.Result : QuickAssistBridge.Result.NotFound;
            Journal.Write("help", result switch
            {
                QuickAssistBridge.Result.Sent => "code envoyé à Assistance rapide",
                QuickAssistBridge.Result.Written => "code inscrit dans Assistance rapide",
                _ => "case du code introuvable, code copié",
            }, _current);
            if (result == QuickAssistBridge.Result.NotFound)
            {
                // Plan B: the code is ready to paste in Quick Assist's own box.
                try { Clipboard.SetText(code); } catch (System.Runtime.InteropServices.ExternalException) { }
                _overlay.SetHelpNote("Code copié : collez-le (Ctrl+V) dans la case de l'Assistance rapide.");
            }
            else _overlay.SetHelpNote(result == QuickAssistBridge.Result.Sent
                ? "Code envoyé. Cliquez sur « Autoriser » quand votre proche le demande."
                : "Code inscrit dans Assistance rapide : cliquez sur « Envoyer ».");
        }));
    }

    void OpenHelp()
    {
        // Quick Assist ships with Windows 10/11 (Microsoft Store app). Its URI scheme is tried first.
        foreach (var target in new[] { "ms-quick-assist:", "quickassist.exe" })
        {
            try
            {
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                Journal.Write("help", "Assistance rapide ouverte", _current);
                // Telly is full screen: step aside so Quick Assist is in front, and come back when it closes.
                Topmost = false;
                WindowState = WindowState.Minimized;
                _assistSeen = false;
                _assistWatch.Start();
                return;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { } // try the other way
        }
        _overlay.ShowMessage("Assistance rapide est introuvable.\nAppelez votre proche.");
    }

    readonly DispatcherTimer _assistWatch = new() { Interval = TimeSpan.FromSeconds(2) };
    bool _assistSeen;

    /// <summary>Brings Telly back once Quick Assist has been opened and then closed (or never showed up after 30 s).</summary>
    void WatchAssist()
    {
        var running = Process.GetProcessesByName("QuickAssist").Length > 0;
        if (running) { _assistSeen = true; return; }
        if (!_assistSeen && _assistWatch.Tag is DateTime started && DateTime.UtcNow - started < TimeSpan.FromSeconds(30)) return;
        _assistWatch.Stop();
        _assistWatch.Tag = null;
        WindowState = WindowState.Maximized;
        Activate();
        Journal.Write("help", "Assistance rapide fermée, retour à la télé", _current);
    }

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
}
