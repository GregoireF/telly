using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Telly;

/// <summary>
/// Accueil, Google TV style: every category is a row. On the first row the big hero and the large live preview
/// show; further down the top compacts (one line + a small preview) so two rows and a half fit, and ▲ on the
/// first row brings the big hero back.
/// </summary>
public partial class OverlayWindow
{
    const double RowPitch = 232, TileStep = 236 + 22;
    const double RowsTopFull = 440, RowsTopCompact = 222;
    static readonly Rect PreviewFull = new(744, 127, 480, 270), PreviewSmall = new(1000, 92, 224, 126);

    /// <summary>The live preview moved or changed size (MainWindow re-places the video under it).</summary>
    public event Action? PreviewMoved;

    readonly Dictionary<string, double> _rowShift = [];
    bool? _compact;
    double _rowsY = double.NaN;
    int _wheel;

    void RenderHome()
    {
        BuildPills(HomePills, home: true);
        var cats = VisibleCats.ToList();
        var row = _nav.Row;
        SetCompact(_nav.Compact);

        if (Focused is Channel cur)
        {
            HeroNum.Text = cur.Badge;
            HeroName.Text = cur.Name;
            HeroCat.Text = _nav.Cat;
            RenderGuide(cur);
            var fav = Favorites.Contains(cur);
            FavButton.Background = fav ? Amber : new SolidColorBrush(Color.FromArgb(0x24, 255, 255, 255));
            FavStar.Fill = fav ? new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x11)) : Brushes.Transparent;
            FavStar.Stroke = fav ? new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x11)) : (Brush)FindResource("Fg");
            FavLabel.Text = fav ? "Dans vos favoris" : "Ajouter aux favoris · F";
            CNum.Text = cur.Badge;
            CName.Text = cur.Name;
            CProgramme.Text = Epg.For(cur).Now is { } now ? $"{now.Title} · {now.Start:HH:mm} – {now.Stop:HH:mm}" : _nav.Cat;
            _ = SetTintAsync(cur);
        }

        Rows.Children.Clear();
        for (int r = 0; r < cats.Count; r++)
            Rows.Children.Add(BuildRow(cats[r], r == row, Math.Abs(r - row) <= 2));

        // The current row slides to the top of the rows area; the area itself moves up when the hero compacts.
        var y = -row * RowPitch;
        if (y != _rowsY)
        {
            _rowsY = y;
            RowsShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(y, TimeSpan.FromMilliseconds(320)) { EasingFunction = Ease });
        }
    }

    static readonly IEasingFunction Ease = Freeze(new CubicEase { EasingMode = EasingMode.EaseOut });

    /// <summary>One row: its title and its tiles. Rows far from the current one stay empty (same height) to keep zapping fast.</summary>
    FrameworkElement BuildRow(string cat, bool current, bool filled)
    {
        // Fixed geometry, clipped: a bigger text size (Réglages) must never push a row into the next one.
        var box = new Grid { Height = RowPitch, ClipToBounds = true };
        box.Children.Add(new TextBlock
        {
            Text = cat == Categories.Fav ? "Vos chaînes préférées" : cat,
            FontSize = 22,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(16, 6, 0, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Foreground = (Brush)FindResource(current ? "Fg" : "Muted"),
        });
        var clip = new Canvas { Height = RowPitch - 40, Width = 1240, ClipToBounds = true, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 40, 0, 0) };
        box.Children.Add(clip);
        if (!filled) return box;

        var list = List(cat);
        if (list.Count == 0)
        {
            clip.Children.Add(new TextBlock
            {
                Text = "Aucune chaîne pour l'instant : sur une chaîne, appuyez sur F pour l'ajouter ici.",
                FontSize = 19,
                Foreground = (Brush)FindResource("Soft"),
                Margin = new Thickness(16, 24, 0, 0),
            });
            return box;
        }

        var focus = current ? Math.Clamp(_nav.Focus, 0, list.Count - 1) : _nav.Remembered(cat);
        var tiles = new StackPanel { Orientation = Orientation.Horizontal };
        // 16 px of air above: the focused tile grows 6 % and its ring stands 7 px out, it must never be cut.
        Canvas.SetLeft(tiles, 22); Canvas.SetTop(tiles, 16);
        for (int i = 0; i < list.Count; i++) tiles.Children.Add(HomeTile(list[i], current && i == focus, cat));
        clip.Children.Add(tiles);

        // Keep the focused tile in view: it sits second from the left once the row scrolls.
        var to = -Math.Min(Math.Max(0, focus - 1) * TileStep, Math.Max(0, list.Count * TileStep - 1200));
        var from = _rowShift.TryGetValue(cat, out var f) ? f : to;
        _rowShift[cat] = to;
        var shift = new TranslateTransform(from, 0);
        tiles.RenderTransform = shift;
        if (from != to) shift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(250)) { EasingFunction = Ease });
        return box;
    }

    /// <summary>Big hero + large preview on the first row; one line + small preview below it.</summary>
    void SetCompact(bool compact)
    {
        if (_compact == compact) return;
        var first = _compact is null;
        _compact = compact;

        var p = compact ? PreviewSmall : PreviewFull;
        var k = p.Width / PreviewFull.Width;
        PreviewScale.ScaleX = PreviewScale.ScaleY = k;
        PreviewSlot.Margin = new Thickness(p.Left, p.Top, 0, 0);
        PreviewLabel.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        PreviewShadow.Margin = new Thickness(p.Left, p.Top, 0, 0);
        PreviewShadow.Width = p.Width; PreviewShadow.Height = p.Height;
        PreviewShadow.CornerRadius = new CornerRadius(22 * k);
        PreviewOutline.Margin = new Thickness(p.Left - 1, p.Top - 1, 0, 0);
        PreviewOutline.Width = p.Width + 2; PreviewOutline.Height = p.Height + 2;
        PreviewOutline.CornerRadius = new CornerRadius(22 * k + 1);
        HoleGeo.Rect = p;
        HoleGeo.RadiusX = HoleGeo.RadiusY = 22 * k;

        var top = compact ? RowsTopCompact : RowsTopFull;
        if (first) RowsClip.Margin = new Thickness(0, top, 0, 0);
        else RowsClip.BeginAnimation(MarginProperty, new ThicknessAnimation(new Thickness(0, top, 0, 0), TimeSpan.FromMilliseconds(320)) { EasingFunction = Ease });

        FrameworkElement show = compact ? HeroCompact : HeroFull, hide = compact ? HeroFull : HeroCompact;
        hide.BeginAnimation(OpacityProperty, null);
        hide.Visibility = Visibility.Collapsed;
        show.Visibility = Visibility.Visible;
        show.BeginAnimation(OpacityProperty, first ? null : new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = Ease });

        if (!first && Mode == UiMode.Home) Dispatcher.BeginInvoke(() => PreviewMoved?.Invoke(), System.Windows.Threading.DispatcherPriority.Render);
    }

    /// <summary>Mouse wheel on the Accueil: rows up and down; with Shift, the tiles of the row left and right.</summary>
    void OnHomeWheel(object sender, MouseWheelEventArgs e)
    {
        if (Mode != UiMode.Home || DialogOpen) return;
        e.Handled = true;
        // Touchpads send many small steps: act once per notch (120).
        _wheel += e.Delta;
        if (Math.Abs(_wheel) < Mouse.MouseWheelDeltaForOneLine) return;
        var d = _wheel < 0 ? +1 : -1;
        _wheel = 0;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) MoveFocus(d); else MoveRow(d);
    }
}
