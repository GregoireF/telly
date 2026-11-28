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
    // ---------- Radio v2 ----------

    public event Action? PauseRequested;
    public event Action? BackToTv;
    static readonly string[] Families = ["Toutes", "Info", "Musique", "Culture"];
    string _family = "Toutes";
    int _rFocus;
    bool _paused;

    List<Channel> Stations => Lineup.Arrange("Radio", _channels.Where(c => c.Kind == "radio" && !Prefs.Current.Hidden.Contains(c.Id)
        && (_family == "Toutes" || c.Family == _family)));

    public void ShowRadio()
    {
        var l = Stations;
        if (_playing is { Kind: "radio" } p && l.FindIndex(c => c.Id == p.Id) is var i and >= 0) _rFocus = i;
        SetMode(UiMode.Radio);
    }

    public void SetRadioState(bool paused) { _paused = paused; if (Mode == UiMode.Radio) RenderRadio(); }
    public void SetNowPlaying(string? text) => RNowPlaying.Text = string.IsNullOrWhiteSpace(text) ? "En direct" : text;

    bool HandleRadioKey(Key key)
    {
        var l = Stations;
        switch (key)
        {
            case Key.Up or Key.PageUp: if (l.Count > 0) { _rFocus = (_rFocus - 1 + l.Count) % l.Count; RenderRadio(); RestartDwell(); } return true;
            case Key.Down or Key.PageDown: if (l.Count > 0) { _rFocus = (_rFocus + 1) % l.Count; RenderRadio(); RestartDwell(); } return true;
            case Key.Left or Key.Right:
                {
                    var i = Array.IndexOf(Families, _family);
                    _family = Families[(i + (key == Key.Left ? -1 : 1) + Families.Length) % Families.Length];
                    _rFocus = Math.Max(0, Stations.FindIndex(c => c.Id == _playing?.Id));
                    RenderRadio();
                    return true;
                }
            case Key.Enter: if (RadioFocused is Channel c) { _dwell.Stop(); PlayRequested?.Invoke(c, true); } return true;
            case Key.Space: PauseRequested?.Invoke(); return true;
            case Key.Escape or Key.Back: BackToTv?.Invoke(); return true;
        }
        return false;
    }

    Channel? RadioFocused { get { var l = Stations; return l.Count == 0 ? null : l[Math.Clamp(_rFocus, 0, l.Count - 1)]; } }

    void RenderRadio()
    {
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        RClock.Text = DateTime.Now.ToString("HH:mm", fr);
        RDate.Text = (WeatherText.Visibility == Visibility.Visible ? WeatherText.Text : "") + DateTime.Now.ToString("dddd d MMMM", fr);

        // Family pills
        RFilters.Children.Clear();
        foreach (var f in Families)
        {
            bool on = f == _family;
            var pill = new Border
            {
                Height = 38,
                CornerRadius = new CornerRadius(19),
                Padding = new Thickness(on ? 16 : 14, 0, on ? 16 : 14, 0),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                Background = on ? new SolidColorBrush(Color.FromArgb(0xEB, 255, 255, 255)) : Brushes.Transparent,
                Child = new TextBlock
                {
                    Text = f,
                    FontSize = 17,
                    FontWeight = on ? FontWeights.Bold : FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = on ? (Brush)FindResource("Ink") : new SolidColorBrush(Color.FromRgb(0xC9, 0xC9, 0xCF))
                },
            };
            var target = f;
            pill.MouseLeftButtonUp += (_, _) => { _family = target; _rFocus = 0; RenderRadio(); };
            RFilters.Children.Add(pill);
        }

        // Station rows: the focused one large and white, the others light
        RRows.Children.Clear();
        var list = Stations;
        for (int i = 0; i < list.Count; i++)
        {
            var c = list[i];
            bool on = i == _rFocus;
            var row = new Grid { Height = on ? 72 : 60, Margin = new Thickness(0, 0, 0, 6), Cursor = Cursors.Hand };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(new TextBlock
            {
                Text = c.Number.ToString(),
                FontFamily = (FontFamily)FindResource("Display"),
                FontWeight = FontWeights.Bold,
                FontSize = on ? 26 : 22,
                Foreground = on ? (Brush)FindResource("Ink") : Amber,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(18, 0, 0, 0)
            });
            var plate = new Border
            {
                Width = on ? 96 : 84,
                Height = on ? 48 : 42,
                CornerRadius = new CornerRadius(on ? 10 : 9),
                Background = on ? Brushes.White : PlateWhite,
                BorderBrush = on ? new SolidColorBrush(Color.FromRgb(0xE4, 0xE4, 0xE7)) : null,
                BorderThickness = new Thickness(on ? 1 : 0),
                Child = LogoBox(c, 1300, on ? 80 : 70, 30, 14)
            };
            Grid.SetColumn(plate, 1); row.Children.Add(plate);
            var name = new TextBlock
            {
                Text = c.Name,
                FontSize = on ? 21 : 19,
                FontWeight = on ? FontWeights.Bold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(16, 0, 0, 0),
                Foreground = on ? (Brush)FindResource("Ink") : (Brush)FindResource("Soft"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(name, 2); row.Children.Add(name);
            var card = new Border
            {
                CornerRadius = new CornerRadius(on ? 16 : 14),
                Background = on ? (Brush)FindResource("Fg") : Brushes.Transparent,
                Child = row,
                Effect = on ? new DropShadowEffect { BlurRadius = 34, ShadowDepth = 14, Direction = 270, Opacity = 0.5 } : null,
                Margin = new Thickness(0, 0, 0, 6)
            };
            var idx = i;
            card.MouseLeftButtonUp += (_, _) => { _rFocus = idx; _dwell.Stop(); PlayRequested?.Invoke(c, true); RenderRadio(); };
            RRows.Children.Add(card);
        }
        // keep the focused row in view
        RRowsShift.Y = -Math.Max(0, (_rFocus - 5) * 66);

        // Now playing: the station really playing (focus only previews which one OK / the pause will open)
        var cur = _playing is { Kind: "radio" } ? _playing : RadioFocused;
        if (cur is null) return;
        RStation.Text = cur.Name;
        RListening.Text = (_paused ? "EN PAUSE · " : "EN ÉCOUTE · ") + cur.Number;
        RLogo.Children.Clear();
        RLogo.Children.Add(LogoBox(cur, 9000, 270, 90, 44));
        RPause.Content = _paused ? "▶  Reprendre" : "❚❚  Pause";
        _ = SetRadioTintAsync(cur);
    }

    async Task SetRadioTintAsync(Channel c)
    {
        var col = (await LogoCache.GetAsync(c.Logo))?.Tint ?? (c.Family switch
        {
            "Musique" => Color.FromRgb(0xDB, 0x27, 0x77),
            "Culture" => Color.FromRgb(0x7C, 0x3A, 0xED),
            _ => Color.FromRgb(0xCA, 0x8A, 0x04),
        });
        RTint1.Color = col;
        RTint2.Color = Color.FromArgb(0, col.R, col.G, col.B);
    }

    void StartEq()
    {
        var bars = new[] { Eq1, Eq2, Eq3, Eq4 };
        var delays = new[] { 0.0, 0.2, 0.45, 0.1 };
        for (int i = 0; i < bars.Length; i++)
        {
            var a = new DoubleAnimation(0.25, 1, TimeSpan.FromSeconds(0.55))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                BeginTime = TimeSpan.FromSeconds(delays[i]),
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            bars[i].BeginAnimation(ScaleTransform.ScaleYProperty, _paused ? null : a);
        }
    }

    void StopEq() { foreach (var b in new[] { Eq1, Eq2, Eq3, Eq4 }) b.BeginAnimation(ScaleTransform.ScaleYProperty, null); }
}
