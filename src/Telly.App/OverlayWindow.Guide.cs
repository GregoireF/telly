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
    // ---------- C · Guide des chaînes ----------

    UiMode _beforeGuide = UiMode.Watching, _beforeHelp = UiMode.Watching;

    public void ShowGuide()
    {
        if (Mode is not (UiMode.Guide or UiMode.Help)) _beforeGuide = Mode == UiMode.Bandeau ? UiMode.Watching : Mode;
        if (_nav.Cat == Categories.Fav && List(_nav.Cat).Count == 0) _nav.Cat = "Info";
        GuideBackdrop.Source = Backdrop.Source;
        _query = ""; _hits = []; // every visit starts without a search
        SetMode(UiMode.Guide);
    }

    bool HandleGuideKey(Key key)
    {
        switch (key)
        {
            case Key.Up or Key.PageUp: MoveFocus(-1); return true;
            case Key.Down or Key.PageDown: MoveFocus(+1); return true;
            case Key.Left: MoveCat(-1); RestartDwell(); return true;
            case Key.Right: MoveCat(+1); RestartDwell(); return true;
            case Key.Enter: Watch(); return true;
            case Key.Escape or Key.Back: SetMode(_beforeGuide == UiMode.Home ? UiMode.Home : UiMode.Watching); return true;
        }
        return false;
    }

    // ---------- Search: typing in the Guide finds a show (GuideSearch) ----------

    string _query = "";
    List<GuideSearch.Hit> _hits = [];
    int _hit;

    /// <summary>
    /// In the Guide, letters type a search, so « football » or « météo » can be typed whole: no letter acts as a
    /// command there. With nothing typed, Espace adds the focused channel to the favourites. Returns false for the
    /// keys the Guide itself handles.
    /// </summary>
    public bool HandleGuideTyping(Key key)
    {
        if (Mode != UiMode.Guide) return false;
        if (key is >= Key.A and <= Key.Z) { Search(_query + (char)('a' + (key - Key.A))); return true; }
        if (key == Key.Space)
        {
            if (_query.Length == 0) ToggleFavorite();
            else Search(_query + " ");
            return true;
        }
        if (_query.Length == 0) return false;
        switch (key)
        {
            case Key.Back: Search(_query[..^1]); return true;
            case Key.Escape: Search(""); return true;
            case Key.Up or Key.PageUp: _hit = Math.Max(0, _hit - 1); Render(); return true;
            case Key.Down or Key.PageDown: _hit = Math.Min(Math.Max(0, _hits.Count - 1), _hit + 1); Render(); return true;
            case Key.Enter:
                if (_hits.Count > 0) { var c = _hits[_hit].Channel; Search(""); PlayRequested?.Invoke(c, true); }
                return true;
            case Key.Left or Key.Right: return true; // categories do not apply to search results
        }
        return false;
    }

    void Search(string query)
    {
        _query = query;
        _hits = _query.Trim().Length == 0 ? [] : GuideSearch.Find(_query, _channels, DateTimeOffset.Now);
        _hit = 0;
        Render();
    }

    void RenderSearch()
    {
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        // The search line takes the place of the category pills.
        GPills.Children.Clear();
        var line = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        line.Children.Add(new TextBlock { Text = "Chercher :", FontSize = 19, Foreground = (Brush)FindResource("Soft"), Margin = new Thickness(4, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
        line.Children.Add(new TextBlock { Text = _query + "▌", FontSize = 22, FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("Fg"), VerticalAlignment = VerticalAlignment.Center });
        line.Children.Add(new TextBlock
        {
            Text = _hits.Count == 0 ? "aucune émission" : $"{_hits.Count} émission{(_hits.Count > 1 ? "s" : "")}",
            FontSize = 17,
            Foreground = (Brush)FindResource("Muted"),
            Margin = new Thickness(16, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        });
        GPills.Children.Add(new Border { Height = 38, CornerRadius = new CornerRadius(19), Padding = new Thickness(14, 0, 18, 0), Background = new SolidColorBrush(Color.FromArgb(0x24, 255, 255, 255)), Child = line });

        GRows.Children.Clear();
        for (var i = 0; i < _hits.Count; i++)
        {
            var (c, show, onNow) = (_hits[i].Channel, _hits[i].Show, _hits[i].OnNow);
            bool on = i == _hit;
            var when = onNow ? "En cours" : show.Start.Date == DateTimeOffset.Now.Date ? show.Start.ToString("HH:mm", fr)
                : show.Start.Date == DateTimeOffset.Now.Date.AddDays(1) ? "demain " + show.Start.ToString("HH:mm", fr)
                : show.Start.ToString("dddd HH:mm", fr);
            var g = new Grid { Height = on ? 80 : 68 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(new TextBlock
            {
                Text = c.Badge,
                FontFamily = (FontFamily)FindResource("Display"),
                FontWeight = FontWeights.Bold,
                FontSize = on ? 30 : 26,
                Foreground = on ? (Brush)FindResource("Ink") : Amber,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(18, 0, 0, 0),
            });
            var plate = new Border
            {
                Width = on ? 104 : 92,
                Height = on ? 56 : 48,
                CornerRadius = new CornerRadius(on ? 10 : 9),
                Background = on ? Brushes.White : PlateWhite,
                Child = LogoBox(c, 1500, on ? 84 : 74, 36, 14),
            };
            Grid.SetColumn(plate, 1); g.Children.Add(plate);
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 12, 0) };
            texts.Children.Add(new TextBlock
            {
                Text = show.Title,
                FontSize = on ? 22 : 20,
                FontWeight = on ? FontWeights.Bold : FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = on ? (Brush)FindResource("Ink") : (Brush)FindResource("Soft"),
            });
            texts.Children.Add(new TextBlock
            {
                Text = $"{when} · {c.Name}",
                FontSize = 16,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = on ? new SolidColorBrush(Color.FromRgb(0x52, 0x52, 0x5B)) : (Brush)FindResource("Muted"),
            });
            Grid.SetColumn(texts, 2); g.Children.Add(texts);
            var index = i;
            var card = new Border
            {
                CornerRadius = new CornerRadius(on ? 16 : 14),
                Child = g,
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand,
                Background = on ? (Brush)FindResource("Fg") : Brushes.Transparent,
                Effect = on ? new DropShadowEffect { BlurRadius = 34, ShadowDepth = 14, Direction = 270, Opacity = 0.5 } : null,
            };
            card.MouseLeftButtonUp += (_, _) => { _hit = index; HandleGuideTyping(Key.Enter); };
            GRows.Children.Add(card);
        }
        GRowsShift.Y = -Math.Max(0, (_hit - 4) * 76);

        GKeys.Inlines.Clear();
        foreach (var (k, what) in new[] { ("▲ ▼", "choisir"), ("Entrée", "regarder"), ("Retour", "effacer"), ("Échap", "annuler") })
        {
            GKeys.Inlines.Add(new System.Windows.Documents.Run(k) { FontWeight = FontWeights.Bold, Foreground = (Brush)FindResource("Fg") });
            GKeys.Inlines.Add(new System.Windows.Documents.Run($" {what}    "));
        }

        // The right side tells about the focused show and its channel.
        GNowLabel.Text = "Émission"; GNextLabel.Text = "Quand";
        if (_hits.Count == 0) { GNum.Text = ""; GName.Text = "Aucune émission"; GNow.Text = "Essayez un autre mot."; GNext.Text = ""; GuideLogo.Children.Clear(); return; }
        var h = _hits[_hit];
        GNum.Text = h.Channel.Badge; GName.Text = h.Channel.Name;
        GNow.Text = h.Show.SubTitle is { } sub ? $"{h.Show.Title} · {sub}" : h.Show.Title;
        GNext.Text = (h.OnNow ? "En ce moment, " : h.Show.Start.ToString("dddd d MMMM, ", fr)) + $"{h.Show.Start:HH:mm}–{h.Show.Stop:HH:mm}";
        GuideLogo.Children.Clear();
        GuideLogo.Children.Add(LogoBox(h.Channel, 7000, 190, 90, 30));
        _ = SetGuideTintAsync(h.Channel);
    }

    System.Windows.Documents.Inline[]? _guideKeys;

    void RenderGuideScreen()
    {
        // The default key hints, saved once to come back to them after a search.
        _guideKeys ??= [.. GKeys.Inlines];
        if (_query.Length > 0) { RenderGuideTimes(); RenderSearch(); return; }
        if (GKeys.Inlines.Count != _guideKeys.Length || GKeys.Inlines.FirstInline != _guideKeys[0])
        {
            GKeys.Inlines.Clear();
            GKeys.Inlines.AddRange(_guideKeys);
        }
        RenderGuideTimes();
        RenderGuideRows();
    }

    void RenderGuideTimes()
    {
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        GClock.Text = DateTime.Now.ToString("HH:mm", fr);
        GMeta.Text = (WeatherText.Visibility == Visibility.Visible ? WeatherText.Text : "") + DateTime.Now.ToString("dddd d MMMM", fr);
    }

    void RenderGuideRows()
    {
        // Category pills, smaller than on the Accueil
        GPills.Children.Clear();
        foreach (var cat in VisibleCats)
        {
            bool on = cat == _nav.Cat;
            var pill = new Border
            {
                Height = 38,
                CornerRadius = new CornerRadius(19),
                Padding = new Thickness(on ? 16 : 13, 0, on ? 16 : 13, 0),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                Background = on ? new SolidColorBrush(Color.FromArgb(0xEB, 255, 255, 255)) : Brushes.Transparent,
                Child = new TextBlock
                {
                    Text = cat,
                    FontSize = 17,
                    FontWeight = on ? FontWeights.Bold : FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = on ? (Brush)FindResource("Ink") : new SolidColorBrush(Color.FromRgb(0xC9, 0xC9, 0xCF))
                },
            };
            var target = cat;
            pill.MouseLeftButtonUp += (_, _) => { _nav.Select(target); Render(); RestartDwell(); };
            GPills.Children.Add(pill);
        }

        // Rows: focused one large and white with its programme, others light
        GRows.Children.Clear();
        var list = List(_nav.Cat);
        for (int i = 0; i < list.Count; i++)
        {
            var c = list[i];
            bool on = i == _nav.Focus;
            var g = new Grid { Height = on ? 80 : 68 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(new TextBlock
            {
                Text = c.Badge,
                FontFamily = (FontFamily)FindResource("Display"),
                FontWeight = FontWeights.Bold,
                FontSize = on ? 30 : 26,
                Foreground = on ? (Brush)FindResource("Ink") : Amber,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(18, 0, 0, 0)
            });
            var plate = new Border
            {
                Width = on ? 104 : 92,
                Height = on ? 56 : 48,
                CornerRadius = new CornerRadius(on ? 10 : 9),
                Background = on ? Brushes.White : PlateWhite,
                BorderBrush = on ? new SolidColorBrush(Color.FromRgb(0xE4, 0xE4, 0xE7)) : null,
                BorderThickness = new Thickness(on ? 1 : 0),
                Child = LogoBox(c, 1500, on ? 84 : 74, 36, 14)
            };
            Grid.SetColumn(plate, 1); g.Children.Add(plate);
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 12, 0) };
            texts.Children.Add(new TextBlock
            {
                Text = c.Name,
                FontSize = on ? 22 : 20,
                FontWeight = on ? FontWeights.Bold : FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = on ? (Brush)FindResource("Ink") : (Brush)FindResource("Soft")
            });
            var prog = NowLabel(c);
            if (prog.Length > 0)
                texts.Children.Add(new TextBlock
                {
                    Text = prog,
                    FontSize = 16,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Foreground = on ? new SolidColorBrush(Color.FromRgb(0x52, 0x52, 0x5B)) : (Brush)FindResource("Muted")
                });
            Grid.SetColumn(texts, 2); g.Children.Add(texts);
            var card = new Border
            {
                CornerRadius = new CornerRadius(on ? 16 : 14),
                Child = g,
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand,
                Background = on ? (Brush)FindResource("Fg") : Brushes.Transparent,
                Effect = on ? new DropShadowEffect { BlurRadius = 34, ShadowDepth = 14, Direction = 270, Opacity = 0.5 } : null
            };
            var id = c.Id;
            card.MouseLeftButtonUp += (_, _) => { if (_nav.Choose(_nav.Cat, id)) Watch(); else { Render(); RestartDwell(); } };
            GRows.Children.Add(card);
        }
        GRowsShift.Y = -Math.Max(0, (_nav.Focus - 4) * 76);

        // Details of the focused channel
        GNowLabel.Text = "Maintenant"; GNextLabel.Text = "Ensuite";
        if (Focused is not Channel f) return;
        GNum.Text = f.Badge; GName.Text = f.Name;
        var (now, next) = Epg.For(f);
        GNow.Text = now is null ? "En direct" : $"{now.Start:HH:mm}  {now.Title}";
        GNext.Text = next is null ? "—" : $"{next.Start:HH:mm}  {next.Title}";
        GuideLogo.Children.Clear();
        GuideLogo.Children.Add(LogoBox(f, 7000, 190, 90, 30));
        _ = SetGuideTintAsync(f);
    }

    async Task SetGuideTintAsync(Channel c) => GuideTint.Fill = new SolidColorBrush((await LogoCache.GetAsync(c.Logo))?.Tint ?? Color.FromRgb(0x3F, 0x3F, 0x46));
}
