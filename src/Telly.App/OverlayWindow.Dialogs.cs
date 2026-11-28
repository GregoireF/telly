using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Telly;

public partial class OverlayWindow
{
    // ---------- Changement de chaîne (picture late by more than 1 s) ----------

    public void ShowSwitching(Channel c)
    {
        if (Mode is not (UiMode.Watching or UiMode.Bandeau) || c.Kind != "tv") return;
        SwNum.Text = c.Badge; SwName.Text = c.Name;
        SwLogo.Children.Clear();
        SwLogo.Children.Add(LogoBox(c, 12000, 230, 120, 34));
        var l = List(_nav.Cat);
        var i = l.FindIndex(x => x.Id == c.Id);
        if (i >= 0 && l.Count > 1)
        {
            var prev = l[(i - 1 + l.Count) % l.Count]; var next = l[(i + 1) % l.Count];
            SwPrev.Inlines.Clear(); SwPrev.Inlines.Add(new System.Windows.Documents.Run("◀ ") { FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("Fg") }); SwPrev.Inlines.Add($"{prev.Badge} · {prev.Name}");
            SwNext.Inlines.Clear(); SwNext.Inlines.Add(new System.Windows.Documents.Run("▶ ") { FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("Fg") }); SwNext.Inlines.Add($"{next.Badge} · {next.Name}");
        }
        else { SwPrev.Text = ""; SwNext.Text = ""; }
        _ = SetSwitchTintAsync(c);
        SwBar.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-104, 260, TimeSpan.FromSeconds(1.2)) { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
        Switching.Visibility = Visibility.Visible;
        TextScale.Apply(Switching);
    }

    async Task SetSwitchTintAsync(Channel c)
    {
        var col = (await LogoCache.GetAsync(c.Logo))?.Tint ?? Color.FromRgb(0x3F, 0x3F, 0x46);
        SwTint1.Color = col; SwTint2.Color = Color.FromArgb(0, col.R, col.G, col.B);
    }

    public void HideSwitching()
    {
        if (Switching.Visibility != Visibility.Visible) return;
        Switching.Visibility = Visibility.Collapsed;
        SwBar.BeginAnimation(TranslateTransform.XProperty, null);
    }

    // ---------- Aide à distance ----------

    public event Action? HelpOpenRequested;

    public void ShowHelpScreen()
    {
        if (Mode != UiMode.Help) { _beforeHelp = Mode == UiMode.Bandeau ? UiMode.Watching : Mode; SetHelpCode(""); }
        SetMode(UiMode.Help);
    }

    public void SetHelpNote(string text) => HelpNote.Text = text;

    /// <summary>The code typed or pasted in the 6 boxes of the Aide à distance screen (see <see cref="AssistCode"/>).</summary>
    public string HelpCode { get; private set; } = "";

    /// <summary>Writes the code into the 6 boxes, one character each, in the design's own boxes and style.</summary>
    public void SetHelpCode(string code)
    {
        HelpCode = code;
        var boxes = CodeBoxes.Children.OfType<Border>().ToList();
        for (var i = 0; i < boxes.Count; i++)
        {
            if (boxes[i].Child is not TextBlock t)
            {
                boxes[i].Child = t = new TextBlock
                {
                    FontFamily = (FontFamily)FindResource("Display"),
                    FontWeight = FontWeights.Bold,
                    FontSize = 26,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };
            }
            t.Text = i < code.Length ? code[i].ToString() : "";
        }
    }

    // ---------- Dialogs: Fermer Telly ?, Vous regardez toujours ? ----------

    public enum DialogKind { Quit, Idle, Paused, Uninstall, UninstallData }
    public event Action<DialogKind, int>? DialogChoice; // button index: 0 = default
    DialogKind _dlg;
    int _dlgFocus;
    public bool DialogOpen => Dialog.Visibility == Visibility.Visible;
    bool OverLive => Mode is UiMode.Watching or UiMode.Bandeau;

    public void ShowQuit(Channel? resumeOn)
    {
        DlgTitle.Text = "Fermer Telly ?";
        DlgText.Inlines.Clear();
        DlgText.Inlines.Add("Vous retrouverez ");
        if (resumeOn is not null) DlgText.Inlines.Add(new System.Windows.Documents.Run($"{resumeOn.Badge} · {resumeOn.Name}") { FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("Fg") });
        DlgText.Inlines.Add(" à la prochaine ouverture.");
        DlgNote.Text = "Le choix par défaut est « Continuer ». Échap ferme cette fenêtre.";
        DlgRing.Visibility = Visibility.Collapsed;
        OpenDialog(DialogKind.Quit, ["Continuer à regarder", "Fermer"], 680);
    }

    public void ShowIdle(int secondsLeft)
    {
        DlgTitle.Text = "Vous regardez toujours ?";
        DlgText.Text = "Aucune touche depuis 4 heures. Sans réponse, Telly se met en pause pour économiser votre connexion.";
        DlgNote.Text = "N'importe quelle touche fonctionne aussi.";
        DlgRing.Visibility = Visibility.Visible;
        if (!DialogOpen || _dlg != DialogKind.Idle) OpenDialog(DialogKind.Idle, ["Oui, je regarde"], 760);
        SetRing(secondsLeft, 60);
    }

    public void ShowPaused()
    {
        DlgTitle.Text = "Telly est en pause";
        DlgText.Text = "Le direct est arrêté pour économiser votre connexion. Appuyez sur une touche pour reprendre.";
        DlgNote.Text = "";
        DlgRing.Visibility = Visibility.Collapsed;
        OpenDialog(DialogKind.Paused, ["Reprendre la télé"], 760);
    }

    /// <summary>Désinstaller, step 1 of 2: "Annuler" is the default answer so nothing happens by mistake.</summary>
    public void ShowUninstall()
    {
        DlgTitle.Text = "Désinstaller Telly ?";
        DlgText.Text = "Telly va être retiré de cet ordinateur. Vous pourrez le réinstaller plus tard.";
        DlgNote.Text = "Le choix par défaut est « Annuler ». Échap ferme cette fenêtre.";
        DlgRing.Visibility = Visibility.Collapsed;
        OpenDialog(DialogKind.Uninstall, ["Annuler", "Continuer"], 760);
    }

    /// <summary>Désinstaller, step 2 of 2: keep the viewer's channels for a reinstall (default) or erase everything.</summary>
    public void ShowUninstallData()
    {
        DlgTitle.Text = "Garder vos chaînes ?";
        DlgText.Text = "Vos favoris, listes ajoutées et réglages peuvent rester sur l'ordinateur pour une prochaine installation.";
        DlgNote.Text = "Dans les deux cas, la connexion France TV et les fichiers temporaires sont effacés.";
        DlgRing.Visibility = Visibility.Collapsed;
        OpenDialog(DialogKind.UninstallData, ["Oui, les garder", "Non, tout effacer", "Annuler"], 920);
    }

    void SetRing(int secs, int total)
    {
        DlgSecs.Text = secs.ToString();
        double frac = Math.Clamp(secs / (double)total, 0.0001, 0.9999), r = 64, cx = 75, cy = 75;
        var angle = 2 * Math.PI * frac;
        var end = new Point(cx + r * Math.Sin(angle), cy - r * Math.Cos(angle));
        DlgArc.Data = new PathGeometry([new PathFigure(new Point(cx, cy - r), [new ArcSegment(end, new Size(r, r), 0, frac > 0.5, SweepDirection.Clockwise, true)], false)]);
    }

    void OpenDialog(DialogKind kind, string[] buttons, double width)
    {
        _dlg = kind; _dlgFocus = 0;
        DialogCard.Width = width;
        // Over the live picture the card is frosted glass; over Telly's own screens (Accueil, Guide…) the glass
        // could only blur the video underneath, not the interface, so the card is a solid dark panel there.
        DialogCard.Background = new SolidColorBrush(OverLive ? Color.FromArgb(0x4D, 0x0C, 0x0E, 0x12) : Color.FromArgb(0xF7, 0x12, 0x14, 0x19));
        DlgButtons.Children.Clear();
        for (int i = 0; i < buttons.Length; i++)
        {
            var idx = i;
            var b = new Button { Content = buttons[i], Height = 72, FontSize = 25, Cursor = Cursors.Hand, Focusable = false, Margin = new Thickness(i == 0 ? 0 : 7, 0, i == buttons.Length - 1 ? 0 : 7, 0) };
            b.Click += (_, _) => Choose(idx);
            DlgButtons.Children.Add(b);
        }
        DlgButtons.Columns = buttons.Length;
        StyleDialogButtons();
        Dialog.Visibility = Visibility.Visible;
        TextScale.Apply(Dialog);
        PlaceGlass();
    }

    void StyleDialogButtons()
    {
        int i = 0;
        foreach (Button b in DlgButtons.Children)
        {
            bool on = i++ == _dlgFocus;
            b.Template = UiKit.Template(on ? (Brush)FindResource("Fg") : new SolidColorBrush(Color.FromArgb(0x14, 255, 255, 255)),
                on ? Amber : new SolidColorBrush(Color.FromArgb(0x38, 255, 255, 255)), on ? 4 : 1, 16);
            b.Foreground = on ? (Brush)FindResource("Ink") : (Brush)FindResource("Fg");
            b.FontWeight = on ? FontWeights.Bold : FontWeights.Normal;
        }
    }

    bool HandleDialogKey(Key key)
    {
        int n = DlgButtons.Children.Count;
        if (_dlg is DialogKind.Idle or DialogKind.Paused && key != Key.None) { Choose(0); return true; } // any key
        switch (key)
        {
            case Key.Left or Key.Up: _dlgFocus = Math.Max(0, _dlgFocus - 1); StyleDialogButtons(); return true;
            case Key.Right or Key.Down or Key.Tab: _dlgFocus = Math.Min(n - 1, _dlgFocus + 1); StyleDialogButtons(); return true;
            case Key.Enter or Key.Space: Choose(_dlgFocus); return true;
            case Key.Escape or Key.Back: Choose(0); return true;
        }
        return true; // a dialog swallows other keys
    }

    void Choose(int index)
    {
        var kind = _dlg;
        CloseDialog();
        DialogChoice?.Invoke(kind, index);
    }

    public void CloseDialog() { Dialog.Visibility = Visibility.Collapsed; PlaceGlass(); }

    // ---------- Mise à jour (toast) ----------

    readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(7) };

    /// <summary>Bottom left, or just above the strip while it is open, so the message never covers the tiles.</summary>
    void PlaceToast()
    {
        Toast.Margin = new Thickness(40, 0, 0, Mode == UiMode.Bandeau ? 300 : 40);
        if (Toast.Visibility == Visibility.Visible) PlaceGlass();
    }

    public void ShowToast(string title, string text, bool refreshIcon)
    {
        ToastTitle.Text = title; ToastText.Text = text;
        ToastIcon.Data = Geometry.Parse(refreshIcon ? "M20 12a8 8 0 1 1-2.3-5.7M20 4v5h-5" : "M5 12.5l4.5 4.5L19 7");
        Toast.Visibility = Visibility.Visible;
        PlaceToast();
        ToastBar.BeginAnimation(WidthProperty, new DoubleAnimation(0, 438, _toastTimer.Interval));
        _toastTimer.Stop();
        _toastTimer.Tick -= HideToast; _toastTimer.Tick += HideToast;
        _toastTimer.Start();
        TextScale.Apply(Toast);
        PlaceGlass();
    }

    void HideToast(object? s, EventArgs e) { _toastTimer.Stop(); Toast.Visibility = Visibility.Collapsed; PlaceGlass(); }
}
