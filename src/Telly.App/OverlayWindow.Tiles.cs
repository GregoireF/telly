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
    void RenderGuide(Channel c)
    {
        var (now, next) = Epg.For(c);
        if (now is null) { HeroGuide.Visibility = Visibility.Collapsed; return; }
        HeroGuide.Visibility = Visibility.Visible;
        HeroProgramme.Text = now.SubTitle is null ? now.Title : $"{now.Title} · {now.SubTitle}";
        var minutesLeft = (int)Math.Ceiling((now.Stop - DateTimeOffset.Now).TotalMinutes);
        var left = minutesLeft >= 60 ? $"{minutesLeft / 60} h{(minutesLeft % 60 is var m and > 0 ? $" {m:00}" : "")}" : $"{minutesLeft} min";
        HeroTimes.Text = $"{now.Start:HH:mm} – {now.Stop:HH:mm} · encore {left}";
        HeroProgress.Width = 180 * now.Progress(DateTimeOffset.Now);
        HeroNext.Text = next is null ? "" : $"Ensuite à {next.Start:HH:mm} : {next.Title}";
    }

    /// <summary>"Title · en cours" under a tile when the guide knows the channel.</summary>
    static string NowLabel(Channel c) => Epg.For(c).Now is { } s ? s.Title : "";

    async Task SetTintAsync(Channel c)
    {
        var logo = await LogoCache.GetAsync(c.Logo);
        if (Focused?.Id != c.Id) return;
        var col = logo?.Tint ?? Color.FromRgb(0x3F, 0x3F, 0x46);
        var d = TimeSpan.FromMilliseconds(400);
        TintCenter.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(col, d));
        TintMid.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(Color.FromArgb(0x99, col.R, col.G, col.B), d));
        TintEdge.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(Color.FromArgb(0, col.R, col.G, col.B), d));
    }

    /// <summary>Blurred live picture behind the Accueil ("direct flouté"). Null keeps the plain dark background.</summary>
    public void SetBackdrop(BitmapSource? img)
    {
        Backdrop.Source = img;
        if (Backdrop.Effect is BlurEffect b) b.Radius = 48;
    }

    /// <summary>Landscape background chosen in Réglages (Collines, Montagnes enneigées, Forêt), barely blurred.</summary>
    public void SetLandscape(string key)
    {
        var file = key switch { "montagnes" => "montagnes.jpg", "foret" => "foret.jpg", _ => "collines.jpg" };
        if (Backdrop.Tag as string == file) return;
        Backdrop.Source = new BitmapImage(new Uri($"pack://application:,,,/Images/{file}"));
        Backdrop.Tag = file;
        if (Backdrop.Effect is BlurEffect b) b.Radius = 3;
    }

    /// <summary>The strip over the picture: pills and key hints on top, then the tiles, the focused one first and large.</summary>
    void RenderBandeau()
    {
        bool entry = _entry is not null;
        BPills.Visibility = entry ? Visibility.Collapsed : Visibility.Visible;
        BEntry.Visibility = entry ? Visibility.Visible : Visibility.Collapsed;
        BHints.Visibility = _muted ? Visibility.Collapsed : Visibility.Visible;
        BMute.Visibility = _muted ? Visibility.Visible : Visibility.Collapsed;
        if (_entry is { } e)
        {
            BEntryDigits.Text = e.Digits + (e.WaitingMore ? "_" : "");
            BEntryTitle.Text = e.Title;
            BEntryHint.Text = e.Hint;
            BTimer.BeginAnimation(WidthProperty, new DoubleAnimation(0, 160, e.Duration));
        }
        else BuildPills(BPills, home: false);

        BTiles.Children.Clear();
        var list = List(_nav.Cat);
        if (list.Count == 0) return;
        // A window of tiles starting at the focused one (focused first, then the next ones).
        for (int k = 0; k < Math.Min(list.Count, 5); k++)
        {
            var ch = list[(_nav.Focus + k) % list.Count];
            BTiles.Children.Add(BandeauTile(ch, k == 0, ch.Id == _playing?.Id));
        }
    }

    void BuildPills(StackPanel host, bool home)
    {
        host.Children.Clear();
        foreach (var cat in VisibleCats)
        {
            bool on = cat == _nav.Cat;
            var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (cat == Categories.Fav)
                content.Children.Add(new Path { Data = Geometry.Parse(StarData), Fill = Amber, Width = 16, Height = 16, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            content.Children.Add(new TextBlock
            {
                Text = cat,
                FontSize = 18,
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = on ? FontWeights.Bold : FontWeights.Normal,
                Foreground = on ? (Brush)FindResource("Ink") : home ? (Brush)FindResource("Soft") : new SolidColorBrush(Color.FromRgb(0xC9, 0xC9, 0xCF)),
            });
            var pill = new Border
            {
                Height = home ? 42 : 40,
                CornerRadius = new CornerRadius(home ? 21 : 20),
                Child = content,
                Cursor = Cursors.Hand,
                // 8 pills instead of the design's 7: slightly tighter padding so the clock keeps its room.
                Padding = new Thickness(on ? (home ? 15 : 18) : (home ? 11 : 16), 0, on ? (home ? 15 : 18) : (home ? 11 : 16), 0),
                Margin = new Thickness(0, 0, home ? 3 : 6, 0),
                Background = on ? new SolidColorBrush(Color.FromArgb(home ? (byte)0xF0 : (byte)0xEB, 255, 255, 255)) : Brushes.Transparent,
            };
            var target = cat;
            pill.MouseLeftButtonUp += (_, _) => { _nav.Select(target); Render(); if (Mode == UiMode.Bandeau) ShowBandeau(); };
            host.Children.Add(pill);
        }
    }

    UIElement HomeTile(Channel c, bool on, string cat)
    {
        var g = new Grid();
        var logoHost = LogoBox(c, area: 5200, maxW: 170, maxH: 78, fontSize: 26);
        g.Children.Add(logoHost);
        g.Children.Add(new TextBlock
        {
            Text = c.Badge,
            FontFamily = (FontFamily)FindResource("Display"),
            FontWeight = FontWeights.Bold,
            FontSize = 22,
            Foreground = on ? (Brush)FindResource("Ink") : new SolidColorBrush(Color.FromRgb(0x3F, 0x3F, 0x46)),
            Margin = new Thickness(12, 8, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        });
        if (Favorites.Contains(c) && cat != Categories.Fav)
            g.Children.Add(new Path { Data = Geometry.Parse(StarData), Fill = Amber, Width = 20, Height = 20, Stretch = Stretch.Uniform, Margin = new Thickness(0, 12, 12, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top });

        var plate = new Border { Width = 236, Height = 150, CornerRadius = new CornerRadius(18), Child = g };
        var card = Framed(plate, on, 18, zoom: true, c.Id);
        card.Margin = new Thickness(-RingOut, -RingOut, 22 - RingOut, -RingOut);
        Panel.SetZIndex(card, on ? 1 : 0);
        card.MouseLeftButtonUp += (_, _) =>
        {
            // A first click chooses (in any row), a second one on the chosen tile watches it.
            if (_nav.Choose(cat, c.Id)) { Watch(); return; }
            Render(); RestartDwell();
        };
        return card;
    }

    UIElement BandeauTile(Channel c, bool focused, bool playing)
    {
        double w = focused ? 250 : 200, h = focused ? 140 : 112;
        var g = new Grid();
        g.Children.Add(LogoBox(c, area: (w * 0.7) * (h * 0.56) * 0.55, maxW: w * 0.7, maxH: h * 0.56, fontSize: focused ? 26 : 22));
        g.Children.Add(new TextBlock
        {
            Text = c.Badge,
            FontFamily = (FontFamily)FindResource("Display"),
            FontWeight = FontWeights.Bold,
            FontSize = focused ? 22 : 19,
            Foreground = focused ? (Brush)FindResource("Ink") : new SolidColorBrush(Color.FromRgb(0x3F, 0x3F, 0x46)),
            Margin = new Thickness(focused ? 12 : 10, focused ? 8 : 6, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        });
        var inner = new Border { Height = h, CornerRadius = new CornerRadius(focused ? 16 : 14), Child = g };
        var plate = Framed(inner, focused, focused ? 16 : 14, zoom: false, c.Id);
        plate.Margin = new Thickness(-RingOut, -RingOut, -RingOut, -RingOut);
        var label = new TextBlock
        {
            // Focused tile: the programme on now, when the guide knows it.
            Text = focused ? (NowLabel(c) is { Length: > 0 } p ? p : c.Name) + (playing ? " · en cours" : "") : c.Name,
            FontSize = focused ? 18 : 17,
            Margin = new Thickness(0, 10, 0, 0),
            FontWeight = focused ? FontWeights.Bold : FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = focused ? (Brush)FindResource("Fg") : new SolidColorBrush(Color.FromRgb(0xC9, 0xC9, 0xCF)),
        };
        var col = new StackPanel { Width = w, Margin = new Thickness(0, 0, 18, 0), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Bottom }; // full opacity: translucent plates over the strip read as grey
        col.Children.Add(plate); col.Children.Add(label);
        col.MouseLeftButtonUp += (_, _) => { _dwell.Stop(); PlayRequested?.Invoke(c, true); };
        return col;
    }

    static readonly Brush PlateWhite = Freeze(new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF5)));
    string? _lastFocusId;
    const double RingGap = 4, RingWidth = 3, RingOut = RingGap + RingWidth;

    /// <summary>
    /// Google TV-like focus: the plate stays a clean white card; the selected one gets a thin white ring set a few
    /// pixels away from it (dark gap in between), a deeper shadow, and grows a little — smoothly, and only when the
    /// focus just moved to it, so re-renders do not replay the zoom.
    /// </summary>
    Border Framed(Border plate, bool on, double radius, bool zoom, string id)
    {
        plate.Background = on ? Brushes.White : PlateWhite;
        plate.Effect = on
            ? new DropShadowEffect { BlurRadius = 40, ShadowDepth = 16, Direction = 270, Opacity = 0.6, Color = Colors.Black }
            : new DropShadowEffect { BlurRadius = 18, ShadowDepth = 6, Direction = 270, Opacity = 0.3, Color = Colors.Black };
        var ring = new Border
        {
            Child = plate,
            Padding = new Thickness(RingGap),
            BorderThickness = new Thickness(RingWidth),
            CornerRadius = new CornerRadius(radius + RingOut),
            BorderBrush = on ? Brushes.White : Brushes.Transparent,
            Background = Brushes.Transparent,
            Cursor = zoom ? Cursors.Hand : null,
            RenderTransformOrigin = new Point(0.5, 0.5),
        };
        var target = on && zoom ? 1.06 : 1.0;
        var scale = new ScaleTransform(target, target);
        ring.RenderTransform = scale;
        if (on && zoom && id != _lastFocusId)
        {
            var a = new DoubleAnimation(1.0, 1.06, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            ring.BeginAnimation(OpacityProperty, new DoubleAnimation(0.6, 1, TimeSpan.FromMilliseconds(200)));
            _lastFocusId = id;
        }
        return ring;
    }

    // ---------- Live preview cover (Accueil) ----------

    /// <summary>Logo on the channel colour inside the preview window until the picture really moves.</summary>
    public async void SetPreviewReady(bool ready, Channel? c, string? state = null)
    {
        PreviewCover.Visibility = GuideCover.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
        if (ready || c is null) return;
        PreviewState.Text = state ?? "Chargement du direct…";
        PreviewLogo.Children.Clear();
        PreviewLogo.Children.Add(LogoBox(c, area: 6000, maxW: 170, maxH: 80, fontSize: 30));
        var logo = await LogoCache.GetAsync(c.Logo);
        PreviewTint.Fill = new SolidColorBrush(logo?.Tint ?? Color.FromRgb(0x3F, 0x3F, 0x46));
    }

    /// <summary>
    /// Logo on its plate, optically normalised: every logo gets about the same visible area whatever its aspect ratio
    /// (design: fit(key, area, maxW, maxH)). Name in bold while the logo loads or when there is none.
    /// </summary>
    Grid LogoBox(Channel c, double area, double maxW, double maxH, double fontSize)
    {
        var host = new Grid();
        var name = new TextBlock
        {
            Text = c.Name,
            FontFamily = (FontFamily)FindResource("Display"),
            FontWeight = FontWeights.Bold,
            FontSize = fontSize,
            Foreground = (Brush)FindResource("Ink"),
            TextAlignment = TextAlignment.Center,
        };
        // No logo: the name on one line, shrunk to fit the plate rather than broken mid-word.
        var fit = new Viewbox
        {
            Child = name,
            StretchDirection = StretchDirection.DownOnly,
            MaxWidth = maxW,
            Margin = new Thickness(8, 0, 8, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        host.Children.Add(fit);
        _ = FillLogoAsync(host, fit, c, area, maxW, maxH);
        return host;
    }

    static async Task FillLogoAsync(Grid host, FrameworkElement name, Channel c, double area, double maxW, double maxH)
    {
        var logo = await LogoCache.GetAsync(c.Logo);
        if (logo is null) return;
        double r = logo.Image.PixelWidth / (double)Math.Max(1, logo.Image.PixelHeight);
        // Arte's logo is vertical text: turned to read horizontally.
        bool turn = c.Id == "arte" && r < 0.6;
        if (turn) r = 1 / r;
        double h = Math.Sqrt(area / r), w = h * r;
        if (w > maxW) { w = maxW; h = w / r; }
        if (h > maxH) { h = maxH; w = h * r; }
        var img = new Image { Source = logo.Image, Width = Math.Round(turn ? h : w), Height = Math.Round(turn ? w : h), Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (turn) img.LayoutTransform = new RotateTransform(90);
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        name.Visibility = Visibility.Collapsed;
        host.Children.Add(LightAware(img, logo.Light));
    }

    /// <summary>White logos (Emotion'L, Into Crime…) get a small dark rounded badge so they stay readable on white plates.</summary>
    public static FrameworkElement LightAware(Image img, bool light) => !light ? img : new Border
    {
        Child = img,
        Background = new SolidColorBrush(Color.FromRgb(0x1C, 0x1E, 0x24)),
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(10, 6, 10, 6),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    static async Task SetLogoAsync(Image target, TextBlock fallback, Channel c)
    {
        var logo = await LogoCache.GetAsync(c.Logo);
        if (logo is null) return;
        target.Source = logo.Image;
        fallback.Text = "";
    }
}
