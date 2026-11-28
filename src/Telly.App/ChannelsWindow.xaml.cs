using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using static Telly.UiKit;

namespace Telly;

/// <summary>
/// "Mes chaînes": favourites, hidden channels and the order inside each category, saved in Prefs / favorites.txt.
/// Keyboard first (▲▼ rows, ◀▶ categories, F, M, Ctrl+▲▼), every control also clickable.
/// </summary>
public partial class ChannelsWindow : Window
{
    const string StarData = "M12 17.3 6.2 20.5l1.1-6.5L2.6 9.4l6.5-.9L12 2.6l2.9 5.9 6.5.9-4.7 4.6 1.1 6.5z";
    const string EyeData = "M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z M12,9 A3,3 0 1 1 11.99,9 Z";
    const string EyeOffData = "M3 3l18 18M10.6 5.1A10.6 10.6 0 0 1 12 5c6.4 0 10 7 10 7a17 17 0 0 1-3.2 4.1M6.1 6.1A17.3 17.3 0 0 0 2 12s3.6 7 10 7a9.7 9.7 0 0 0 4.9-1.3";

    readonly List<Channel> _channels;
    readonly string[] _cats = Categories.All.Where(c => c != Categories.Fav).ToArray();
    string _cat;
    int _focus;
    public bool Changed { get; private set; }

    public ChannelsWindow(List<Channel> channels)
    {
        InitializeComponent();
        _channels = channels;
        _cat = _cats[0];
        var snap = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "telly-backdrop.jpg");
        if (System.IO.File.Exists(snap)) try { Bg.Source = new BitmapImage(new Uri(snap)); } catch (Exception ex) when (Expected.Disk(ex) || ex is NotSupportedException) { } // plain background
        Clock.Text = DateTime.Now.ToString("HH:mm");
        PreviewKeyDown += OnKey;
        Loaded += (_, _) => Render();
    }

    List<Channel> Items => Lineup.Arrange(_cat, _channels.Where(c => (c.Category ?? Categories.Tnt) == _cat));

    void OnKey(object sender, KeyEventArgs e)
    {
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var items = Items;
        switch (e.Key)
        {
            case Key.Escape: Close(); break;
            case Key.Up when ctrl: Move(-1); break;
            case Key.Down when ctrl: Move(+1); break;
            case Key.Up: _focus = Math.Max(0, _focus - 1); Render(); break;
            case Key.Down: _focus = Math.Min(items.Count - 1, _focus + 1); Render(); break;
            case Key.Left or Key.Right:
                var i = Array.IndexOf(_cats, _cat);
                _cat = _cats[(i + (e.Key == Key.Left ? -1 : 1) + _cats.Length) % _cats.Length];
                _focus = 0; Render(); break;
            case Key.F: if (items.Count > 0) ToggleFav(items[_focus]); break;
            case Key.M: if (items.Count > 0) ToggleHide(items[_focus]); break;
            default: return;
        }
        e.Handled = true;
    }

    void ToggleFav(Channel c) { Favorites.Toggle(c); Changed = true; Render(); }

    void ToggleHide(Channel c)
    {
        var h = Prefs.Current.Hidden;
        if (!h.Remove(c.Id)) h.Add(c.Id);
        Prefs.Current.Save(); Changed = true; Render();
    }

    void Move(int dir)
    {
        var ids = Items.Select(c => c.Id).ToList();
        int j = _focus + dir;
        if (j < 0 || j >= ids.Count) return;
        (ids[_focus], ids[j]) = (ids[j], ids[_focus]);
        Prefs.Current.Order[_cat] = ids;
        Prefs.Current.Save();
        _focus = j; Changed = true; Render();
    }

    void Render()
    {
        // Categories with counts
        Cats.Children.Clear();
        foreach (var cat in _cats)
        {
            bool on = cat == _cat;
            var n = _channels.Count(c => (c.Category ?? Categories.Tnt) == cat);
            var dock = new DockPanel { Width = 216, LastChildFill = false };
            var count = Text(n.ToString(), on ? 16 : 15, false, on ? new SolidColorBrush(Color.FromRgb(0x52, 0x52, 0x5B)) : new SolidColorBrush(Color.FromRgb(0x8E, 0x8E, 0x96)));
            DockPanel.SetDock(count, Dock.Right);
            dock.Children.Add(count);
            dock.Children.Add(Text(cat, on ? 20 : 19, on, on ? Res("Ink") : Soft));
            var b = new Button { Content = dock, Height = on ? 60 : 56, Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(20, 0, 20, 0), Cursor = Cursors.Hand, Focusable = false };
            b.Template = Template(on ? Res("Fg") : Brushes.Transparent, Brushes.Transparent, 0, 16);
            var target = cat;
            b.Click += (_, _) => { _cat = target; _focus = 0; Render(); };
            Cats.Children.Add(b);
        }

        // Rows
        Heading.Text = _cat;
        Rows.Children.Clear();
        var items = Items;
        _focus = Math.Clamp(_focus, 0, Math.Max(0, items.Count - 1));
        for (int i = 0; i < items.Count; i++) Rows.Children.Add(Row(items[i], i == _focus, i));
        RowsShift.Y = -Math.Max(0, (_focus - 6) * 74);
        TextScale.Apply(Stage);
        Interaction.Apply(Stage);
    }

    UIElement Row(Channel c, bool on, int index)
    {
        bool fav = Favorites.Contains(c), hidden = Prefs.Current.Hidden.Contains(c.Id);
        var fg = on ? Res("Ink") : Res("Fg");
        var btnBg = on ? new SolidColorBrush(Color.FromRgb(0xE4, 0xE4, 0xE7)) : new SolidColorBrush(Color.FromRgb(0x23, 0x26, 0x2E));

        var g = new Grid { Height = 66 };
        foreach (var w in new[] { 62.0, 110, double.NaN, 70, 64, 64, 52 })
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = double.IsNaN(w) ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
        void Put(UIElement e, int col) { Grid.SetColumn(e, col); g.Children.Add(e); }

        Put(new TextBlock { Text = c.Badge, FontFamily = Display, FontWeight = FontWeights.Bold, FontSize = 22, Foreground = on ? Res("Ink") : Res("Accent"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) }, 0);
        Put(new Border { Width = 92, Height = 46, CornerRadius = new CornerRadius(9), Background = Brushes.White, Child = Logo(c, 1100, 76, 32, 13) }, 1);
        Put(new TextBlock { Text = c.Name, FontSize = 20, FontWeight = FontWeights.Bold, Foreground = fg, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis }, 2);
        if (hidden) Put(new TextBlock { Text = "masquée", FontSize = 15, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center }, 3);

        Put(IconButton(new Path { Data = Geometry.Parse(StarData), Stroke = Res("Accent"), StrokeThickness = 2, Fill = fav ? Res("Accent") : Brushes.Transparent, Width = 24, Height = 24, Stretch = Stretch.Uniform },
            btnBg, () => { _focus = index; ToggleFav(c); }, (fav ? "Retirer " : "Ajouter ") + c.Name + (fav ? " des favoris" : " aux favoris")), 4);
        Put(IconButton(new Path { Data = Geometry.Parse(hidden ? EyeOffData : EyeData), Stroke = on ? Res("Ink") : Soft, StrokeThickness = 2, Width = 24, Height = 24, Stretch = Stretch.Uniform, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round },
            btnBg, () => { _focus = index; ToggleHide(c); }, (hidden ? "Afficher " : "Masquer ") + c.Name), 5);
        var order = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        order.Children.Add(Small("▲", btnBg, fg, () => { _focus = index; Move(-1); }, "Monter " + c.Name));
        order.Children.Add(Small("▼", btnBg, fg, () => { _focus = index; Move(+1); }, "Descendre " + c.Name));
        Put(order, 6);

        var card = new Border
        {
            CornerRadius = new CornerRadius(16),
            Margin = new Thickness(0, 0, 0, 8),
            Child = g,
            Opacity = hidden ? 0.5 : 1,
            Background = on ? Res("Fg") : Card,
            Effect = on ? Shadow : null,
        };
        card.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource is not Button) { _focus = index; Render(); } };
        return card;
    }

    static Button IconButton(UIElement icon, Brush bg, Action click, string label)
    {
        var b = new Button { Content = icon, Width = 52, Height = 48, Cursor = Cursors.Hand, Focusable = false, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        b.Template = Template(bg, Brushes.Transparent, 0, 12);
        System.Windows.Automation.AutomationProperties.SetName(b, label);
        b.Click += (_, _) => click();
        return b;
    }

    static Button Small(string glyph, Brush bg, Brush fg, Action click, string label)
    {
        var b = new Button { Content = glyph, Width = 40, Height = 23, FontSize = 12, Foreground = fg, Cursor = Cursors.Hand, Focusable = false, Padding = new Thickness(0), Margin = new Thickness(0, 1, 0, 1) };
        b.Template = Template(bg, Brushes.Transparent, 0, 6);
        System.Windows.Automation.AutomationProperties.SetName(b, label);
        b.Click += (_, _) => click();
        return b;
    }
}
