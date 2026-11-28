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
    // ---------- Number entry (design "Saisie du numéro", made discreet) ----------

    sealed record Entry(string Digits, bool WaitingMore, string Title, string Hint, TimeSpan Duration);
    Entry? _entry;

    /// <summary>Shows the digits typed so far, the channel they lead to, and the countdown before it opens.</summary>
    public void ShowNumberEntry(string digits, Channel? exact, IReadOnlyList<Channel> longer, TimeSpan wait)
    {
        string title, hint;
        if (exact is not null && longer.Count == 0) { title = exact.Name; hint = "Ouverture…  OK pour y aller tout de suite"; }
        else if (exact is not null) { title = exact.Name; hint = $"ou un chiffre de plus ({longer.Count} autres)"; }
        else if (longer.Count > 0)
        {
            // Only the numbers reachable with one more digit ("1" → 13 à 18, not 1000+).
            var next = longer.GroupBy(c => c.Number.ToString().Length).OrderBy(g => g.Key).First().OrderBy(c => c.Number).ToList();
            title = next.Count == 1 ? $"{next[0].Number} · {next[0].Name}" : $"{next[0].Number} à {next[^1].Number}";
            hint = string.Join(", ", next.Take(4).Select(c => c.Name)) + (next.Count > 4 ? "…" : "");
        }
        else { title = "Aucune chaîne"; hint = "Ce numéro n'existe pas"; }
        _entry = new Entry(digits, longer.Count > 0, title, hint, wait);
        // On the Accueil the entry shows in the hero line instead of leaving the Accueil.
        if (Mode == UiMode.Home) HeroCat.Text = $"N° {_entry.Digits}{(_entry.WaitingMore ? "_" : "")} → {title}";
        else ShowBandeau();
    }

    public void EndNumberEntry() { _entry = null; if (Mode != UiMode.Watching) Render(); }

    // ---------- Volume (design "Volume et sourdine", slim gauge, no glass) ----------

    readonly DispatcherTimer _hideVolume = new() { Interval = TimeSpan.FromSeconds(2.5) };
    bool _muted;

    public void ShowVolume(int volume, bool muted)
    {
        _muted = muted;
        var level = muted ? 0 : Math.Clamp(volume, 0, 100) / 100.0;
        VolLabel.Text = muted ? "0" : volume.ToString();
        VolFill.Height = 220 * level;
        VolFill.Background = volume > 90 && !muted ? Amber : (Brush)FindResource("Fg");
        VolIcon.Data = Geometry.Parse(muted ? "M4 9h4l5-4v14l-5-4H4z M17 9l5 6M22 9l-5 6" : "M4 9h4l5-4v14l-5-4H4z M16.5 8.5a5 5 0 0 1 0 7 M19 6a8.5 8.5 0 0 1 0 12");
        VolIcon.Stroke = muted ? Amber : (Brush)FindResource("Fg");
        VolumePanel.Visibility = Visibility.Visible;
        _hideVolume.Stop();
        if (!muted) { _hideVolume.Tick -= HideVolume; _hideVolume.Tick += HideVolume; _hideVolume.Start(); }
        if (Mode == UiMode.Bandeau) Render();
        else if (muted && Mode == UiMode.Watching) ShowBandeau();
    }

    void HideVolume(object? s, EventArgs e) { _hideVolume.Stop(); VolumePanel.Visibility = Visibility.Collapsed; }

    // ---------- Reconnexion (3 states of the design) ----------

    public enum Trouble { Reconnecting, Offline, Unavailable }
    public event Action<Trouble>? TroubleAction;
    Trouble _trouble;

    public void ShowReconnect(Trouble t, Channel c, int attempt, int max, int nextSeconds)
    {
        _trouble = t;
        RNum.Text = c.Badge; RName.Text = c.Name;
        (RPillText.Text, RPill.Background, RPillText.Foreground) = t switch
        {
            Trouble.Offline => ("HORS LIGNE", (Brush)new SolidColorBrush(Color.FromRgb(0x3F, 0x3F, 0x46)), (Brush)FindResource("Fg")),
            Trouble.Unavailable => ("INDISPONIBLE", (Brush)FindResource("Live"), Brushes.White),
            _ => ("RECONNEXION", Amber, (Brush)new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x11))),
        };
        (RTitle.Text, RText.Text, RSecondary.Content) = t switch
        {
            Trouble.Offline => ("Pas de connexion internet", "Vérifiez la box ou le Wi-Fi. Telly reprendra tout seul dès le retour d'internet.", "Écouter la radio"),
            Trouble.Unavailable => ("Cette chaîne ne répond pas", "Le direct est momentanément coupé par la chaîne. Choisissez-en une autre en attendant.", "Autre chaîne"),
            _ => ("Reconnexion en cours…", "La connexion a faibli. Telly reprend tout seul, en qualité plus légère si besoin.", "Passer en mode léger"),
        };
        bool spinning = t == Trouble.Reconnecting;
        RSpinner.Visibility = RRing.Visibility = spinning ? Visibility.Visible : Visibility.Collapsed;
        ROffline.Visibility = t == Trouble.Offline ? Visibility.Visible : Visibility.Collapsed;
        if (spinning) RSpin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1)) { RepeatBehavior = RepeatBehavior.Forever });
        else RSpin.BeginAnimation(RotateTransform.AngleProperty, null);
        RAttempt.Text = t switch
        {
            Trouble.Offline => "Vérification toutes les 30 s",
            Trouble.Unavailable => $"{attempt} essais sur {max} · nouvel essai dans {Math.Max(1, nextSeconds / 60)} min",
            _ => $"Essai {attempt} sur {max}" + (nextSeconds > 0 ? $" · suivant dans {nextSeconds} s" : ""),
        };
        var width = RProgress.Parent is Grid g && g.ActualWidth > 0 ? g.ActualWidth : 900;
        RProgress.Width = t == Trouble.Reconnecting ? width * Math.Clamp(attempt / (double)max, 0.1, 1) : width;
        // Over the live picture a light dim keeps the frozen image visible; over Telly's own screens (radio…) the
        // dim is strong so the message reads on its own instead of mixing with the list underneath.
        RDim.Fill = new SolidColorBrush(OverLive ? Color.FromArgb(0x80, 8, 9, 11) : Color.FromArgb(0xE6, 8, 9, 11));
        Reconnect.Visibility = Visibility.Visible;
    }

    public void HideReconnect() { Reconnect.Visibility = Visibility.Collapsed; RSpin.BeginAnimation(RotateTransform.AngleProperty, null); }

    // ---------- Problème (Telly itself failed) ----------

    public event Action? RestartRequested;

    public async void ShowProblem(Channel? resumeOn, string code)
    {
        PText.Inlines.Clear();
        PText.Inlines.Add(new System.Windows.Documents.Run("Ce n'est pas de votre faute. Telly redémarre tout seul" + (resumeOn is null ? "." : " et reprendra sur ")));
        if (resumeOn is not null)
        {
            PText.Inlines.Add(new System.Windows.Documents.Run($"{resumeOn.Badge} · {resumeOn.Name}") { FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("Fg") });
            PText.Inlines.Add(new System.Windows.Documents.Run("."));
        }
        PCode.Text = "Pour votre proche : " + code + " · rapport enregistré dans le Diagnostic";
        PClock.Text = DateTime.Now.ToString("HH:mm");
        Problem.Visibility = Visibility.Visible;
        for (int s = 5; s > 0; s--)
        {
            PCountdown.Text = $"redémarrage dans {s} s";
            PProgress.Width = 560 * (5 - s + 1) / 5.0;
            await Task.Delay(1000);
            if (Problem.Visibility != Visibility.Visible) return;
        }
        RestartRequested?.Invoke();
    }

    // ---------- Démarrage ----------

    public bool SplashVisible => Splash.Visibility == Visibility.Visible;

    public void ShowSplash(Channel resumeOn)
    {
        SplashText.Inlines.Clear();
        SplashText.Inlines.Add(new System.Windows.Documents.Run("Ouverture de "));
        SplashText.Inlines.Add(new System.Windows.Documents.Run($"{resumeOn.Badge} · {resumeOn.Name}") { FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("Fg") });
        SplashText.Inlines.Add(new System.Windows.Documents.Run(", votre dernière chaîne"));
        SplashBar.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-112, 280, TimeSpan.FromSeconds(1.4))
        { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
        Splash.Visibility = Visibility.Visible;
    }

    public void HideSplash()
    {
        if (!SplashVisible) return;
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(350));
        fade.Completed += (_, _) => { Splash.Visibility = Visibility.Collapsed; Splash.BeginAnimation(OpacityProperty, null); SplashBar.BeginAnimation(TranslateTransform.XProperty, null); };
        Splash.BeginAnimation(OpacityProperty, fade);
    }

    // ---------- Weather on the Accueil ----------

    readonly DispatcherTimer _weatherTimer = new() { Interval = TimeSpan.FromMinutes(30) };

    public void RefreshWeather() => _ = RefreshWeatherAsync();

    async Task RefreshWeatherAsync()
    {
        if (!Prefs.Current.ShowWeather) { WeatherIcon.Visibility = WeatherText.Visibility = Visibility.Collapsed; return; }
        var w = await Weather.GetAsync();
        if (w is null) return; // keep the last value, or nothing
        WeatherIcon.Data = Geometry.Parse(Weather.Icon(w.Code));
        WeatherText.Text = $"{Math.Round(w.Temperature):0}° · ";
        WeatherIcon.Visibility = WeatherText.Visibility = Visibility.Visible;
        WeatherIcon.ToolTip = WeatherText.ToolTip = "Météo : " + Weather.Place;
    }

    public void ShowMessage(string? text)
    {
        MessageText.Text = text ?? "";
        MessageBox.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }
}
