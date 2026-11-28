using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Telly;

/// <summary>
/// The first launch, in five steps: welcome, favourites, town for the weather,
/// start with the computer, the 4 keys. Shown once; choices go to Prefs and Favorites.
/// </summary>
public partial class SetupWindow : Window
{
    const int Steps = 5;
    int _step = 1;
    readonly List<Channel> _channels;
    readonly HashSet<string> _picked = ["bfmtv", "cnews", "lequipe"];
    bool _auto = true;
    Weather.City? _city;
    readonly DispatcherTimer _searchDelay = new() { Interval = TimeSpan.FromMilliseconds(400) };

    // The eight channels offered as favourites.
    static readonly string[] Offered = ["bfmtv", "cnews", "lequipe", "lci", "franceinfo", "france2", "france3", "France24.fr"];

    public SetupWindow(List<Channel> channels)
    {
        InitializeComponent();
        _channels = channels;
        var p = Prefs.Current;
        _auto = p.AutoStart;
        _city = new Weather.City(p.City, "", p.Latitude, p.Longitude);
        CityBox.Text = p.City;
        CityPlaceholder.Visibility = Visibility.Collapsed;
        CityChosen.Text = "Ville retenue : " + p.City;

        NextButton.Click += (_, _) => Next();
        BackButton.Click += (_, _) => Go(_step - 1);
        AutoYes.Click += (_, _) => { _auto = true; RenderAuto(); };
        AutoNo.Click += (_, _) => { _auto = false; RenderAuto(); };
        CityBox.TextChanged += (_, _) =>
        {
            CityPlaceholder.Visibility = CityBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            _searchDelay.Stop(); _searchDelay.Start();
        };
        _searchDelay.Tick += async (_, _) => { _searchDelay.Stop(); await SuggestAsync(); };
        PreviewKeyDown += (_, e) =>
        {
            if (_step == 4 && e.Key is Key.Left or Key.Right) { _auto = e.Key == Key.Left; RenderAuto(); e.Handled = true; }
            if (e.Key == Key.Escape && _step > 1) { Go(_step - 1); e.Handled = true; }
        };
        BuildFavorites();
        RenderAuto();
        // Test hook: --setup-step N opens a given step (nothing is saved unless the last step is confirmed).
        var args = Environment.GetCommandLineArgs();
        var si = Array.IndexOf(args, "--setup-step");
        Go(si >= 0 && si + 1 < args.Length && int.TryParse(args[si + 1], out var n) ? n : 1);
    }

    void Next()
    {
        if (_step < Steps) { Go(_step + 1); return; }
        // "Regarder la télé": save everything and hand over to the TV.
        var p = Prefs.Current;
        p.SetupDone = true;
        p.AutoStart = _auto;
        if (_city is not null) { p.City = _city.Name; p.Latitude = _city.Latitude; p.Longitude = _city.Longitude; }
        p.Save();
        Prefs.ApplyAutoStart(_auto);
        Favorites.Set(Offered.Where(_picked.Contains));
        DialogResult = true;
    }

    void Go(int step)
    {
        _step = Math.Clamp(step, 1, Steps);
        UIElement[] panels = [Step1, Step2, Step3, Step4, Step5];
        for (int i = 0; i < panels.Length; i++) panels[i].Visibility = i == _step - 1 ? Visibility.Visible : Visibility.Collapsed;
        StepLabel.Text = $"Étape {_step} sur {Steps}";
        Dots.Children.Clear();
        for (int i = 1; i <= Steps; i++)
            Dots.Children.Add(new Border
            {
                Width = i == _step ? 40 : 10,
                Height = 10,
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 0, 10, 0),
                Background = i <= _step ? (Brush)FindResource("Fg") : new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)),
            });
        BackButton.Visibility = _step > 1 ? Visibility.Visible : Visibility.Hidden;
        NextButton.Content = _step == 1 ? "Commencer" : _step == Steps ? "Regarder la télé" : "Suivant";
        if (_step == 3) Dispatcher.BeginInvoke(() => { CityBox.Focus(); CityBox.SelectAll(); }, DispatcherPriority.Input);
        else NextButton.Focus();
        Dispatcher.BeginInvoke(() => Interaction.Apply(this), DispatcherPriority.Loaded);
    }

    void BuildFavorites()
    {
        FavGrid.Children.Clear();
        foreach (var id in Offered)
        {
            var c = _channels.FirstOrDefault(x => x.Id == id);
            if (c is null) continue;
            bool on = _picked.Contains(id);
            var g = new Grid();
            var name = new TextBlock { Text = c.Name, FontFamily = (FontFamily)FindResource("Display"), FontWeight = FontWeights.Bold, FontSize = 22, Foreground = (Brush)FindResource("Ink"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(name);
            _ = FillLogoAsync(g, name, c);
            g.Children.Add(new TextBlock { Text = c.Badge, FontFamily = (FontFamily)FindResource("Display"), FontWeight = FontWeights.Bold, FontSize = 20, Foreground = new SolidColorBrush(Color.FromRgb(0x3F, 0x3F, 0x46)), Margin = new Thickness(12, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top });
            if (on)
            {
                var check = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = (Brush)FindResource("Accent"), Margin = new Thickness(0, 10, 10, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
                check.Child = new Path { Data = Geometry.Parse("M5 12.5l4.5 4.5L19 7"), Stroke = new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x11)), StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 18, Height = 18, Stretch = Stretch.Uniform };
                g.Children.Add(check);
            }
            var tile = new Button
            {
                Style = null,
                Height = 118,
                Margin = new Thickness(0, 0, 18, 18),
                Cursor = Cursors.Hand,
                Content = g,
                Opacity = on ? 1 : 0.7,
                Template = TileTemplate(on),
                ToolTip = c.Name,
            };
            AutomationPropertiesHelper(tile, c.Name, on);
            tile.Click += (_, _) => { if (!_picked.Remove(id)) _picked.Add(id); BuildFavorites(); };
            FavGrid.Children.Add(tile);
        }
        Dispatcher.BeginInvoke(() => Interaction.Apply(FavGrid), DispatcherPriority.Loaded);
    }

    static void AutomationPropertiesHelper(Button b, string name, bool on) =>
        System.Windows.Automation.AutomationProperties.SetName(b, name + (on ? ", choisie" : ""));

    ControlTemplate TileTemplate(bool on)
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(18));
        border.SetValue(Border.BackgroundProperty, on ? Brushes.White : (Brush)FindResource("Plate"));
        border.SetValue(Border.BorderBrushProperty, on ? (Brush)FindResource("Accent") : Brushes.Transparent);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(on ? 4 : 0));
        if (on) border.SetValue(EffectProperty, new DropShadowEffect { BlurRadius = 36, ShadowDepth = 16, Direction = 270, Opacity = 0.5 });
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        return new ControlTemplate(typeof(Button)) { VisualTree = border };
    }

    static async Task FillLogoAsync(Grid host, TextBlock name, Channel c)
    {
        var logo = await LogoCache.GetAsync(c.Logo);
        if (logo is null) return;
        double r = logo.Image.PixelWidth / (double)Math.Max(1, logo.Image.PixelHeight), area = 3600;
        double h = Math.Sqrt(area / r), w = h * r;
        if (w > 150) { w = 150; h = w / r; }
        if (h > 60) { h = 60; w = h * r; }
        var img = new Image { Source = logo.Image, Width = w, Height = h, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        name.Visibility = Visibility.Collapsed;
        host.Children.Insert(0, img);
    }

    void RenderAuto()
    {
        void Style(Button b, bool on)
        {
            b.Background = on ? (Brush)FindResource("Fg") : new SolidColorBrush(Color.FromRgb(0x16, 0x18, 0x1D));
            b.Foreground = on ? (Brush)FindResource("Ink") : (Brush)FindResource("Soft");
            b.BorderBrush = on ? (Brush)FindResource("Accent") : Brushes.Transparent;
            b.BorderThickness = new Thickness(on ? 4 : 0);
        }
        Style(AutoYes, _auto);
        Style(AutoNo, !_auto);
    }

    async Task SuggestAsync()
    {
        var text = CityBox.Text.Trim();
        CitySuggestions.Children.Clear();
        if (text.Length < 2 || text == _city?.Name) return;
        var found = await Weather.SearchAsync(text);
        if (CityBox.Text.Trim() != text) return;
        CitySuggestions.Children.Clear();
        foreach (var city in found.Take(4))
        {
            var b = new Button { Style = null, Height = 56, Margin = new Thickness(0, 0, 12, 0), Cursor = Cursors.Hand };
            b.Template = PillTemplate();
            b.Content = city.Region.Length > 0 ? $"{city.Name} · {city.Region}" : city.Name;
            b.Click += (_, _) =>
            {
                _city = city;
                CityBox.Text = city.Name;
                CityChosen.Text = "Ville retenue : " + city.Name + (city.Region.Length > 0 ? $" ({city.Region})" : "");
                CitySuggestions.Children.Clear();
                NextButton.Focus();
            };
            CitySuggestions.Children.Add(b);
        }
    }

    static ControlTemplate PillTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
        border.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(0x1F, 255, 255, 255)));
        border.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(0x38, 255, 255, 255)));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(Border.PaddingProperty, new Thickness(20, 0, 20, 0));
        var text = new FrameworkElementFactory(typeof(ContentPresenter));
        text.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        text.SetValue(TextElement.FontSizeProperty, 20.0);
        text.SetValue(TextElement.ForegroundProperty, Brushes.White);
        border.AppendChild(text);
        return new ControlTemplate(typeof(Button)) { VisualTree = border };
    }
}
