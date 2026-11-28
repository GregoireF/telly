using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Telly;

/// <summary>Small shared building blocks for the full-screen windows (Réglages, Mes chaînes), in the design's tokens.</summary>
public static class UiKit
{
    public static Brush Res(string key) => (Brush)Application.Current.Resources[key];
    public static FontFamily Display => (FontFamily)Application.Current.Resources["Display"];
    public static readonly Brush Card = Frozen(Color.FromArgb(0xD9, 0x16, 0x18, 0x1D));
    public static readonly Brush Idle = Frozen(Color.FromRgb(0x16, 0x18, 0x1D));
    public static readonly Brush Soft = Frozen(Color.FromRgb(0xD4, 0xD4, 0xD8));
    public static readonly Brush Muted = Frozen(Color.FromRgb(0xA1, 0xA1, 0xAA));

    static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    public static TextBlock Text(string s, double size, bool bold = false, Brush? fg = null, bool display = false) => new()
    {
        Text = s,
        FontSize = size,
        FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
        Foreground = fg ?? Res("Fg"),
        FontFamily = display ? Display : (FontFamily)Application.Current.Resources["Body"],
        TextWrapping = TextWrapping.Wrap,
    };

    /// <summary>A big rounded choice button: white with an accent ring when selected, dark otherwise.</summary>
    public static Button Choice(object content, bool selected, Action onClick, double height = 76, double minWidth = 0)
    {
        var b = new Button { Content = content, Height = height, MinWidth = minWidth, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 12, 12), Padding = new Thickness(22, 0, 22, 0) };
        b.Template = Template(selected ? Res("Fg") : Idle, selected ? Res("Accent") : Brushes.Transparent, selected ? 4 : 0, 16);
        b.Foreground = selected ? Res("Ink") : Soft;
        b.FontSize = 20;
        b.FontWeight = selected ? FontWeights.Bold : FontWeights.Normal;
        b.Click += (_, _) => onClick();
        return b;
    }

    /// <summary>Primary (white) or secondary (outlined) action button.</summary>
    public static Button Action(string label, Action onClick, bool primary = true, double height = 64)
    {
        var b = new Button { Content = label, Height = height, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 12, 0), Padding = new Thickness(30, 0, 30, 0), FontSize = 21 };
        b.Template = Template(primary ? Res("Fg") : new SolidColorBrush(Color.FromArgb(0x14, 255, 255, 255)), primary ? Brushes.Transparent : new SolidColorBrush(Color.FromArgb(0x38, 255, 255, 255)), primary ? 0 : 1, 16);
        b.Foreground = primary ? Res("Ink") : Res("Fg");
        b.FontWeight = primary ? FontWeights.Bold : FontWeights.Normal;
        b.Click += (_, _) => onClick();
        return b;
    }

    /// <summary>Button template with a keyboard focus ring in the accent colour (Telly is used with the arrows).</summary>
    public static ControlTemplate Template(Brush bg, Brush border, double borderThickness, double radius)
    {
        var outer = new FrameworkElementFactory(typeof(Border), "focus");
        outer.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius + 4));
        outer.SetValue(Border.PaddingProperty, new Thickness(3));
        outer.SetValue(Border.BorderThicknessProperty, new Thickness(3));
        outer.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
        var inner = new FrameworkElementFactory(typeof(Border));
        inner.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        inner.SetValue(Border.BackgroundProperty, bg);
        inner.SetValue(Border.BorderBrushProperty, border);
        inner.SetValue(Border.BorderThicknessProperty, new Thickness(borderThickness));
        inner.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        inner.AppendChild(cp);
        outer.AppendChild(inner);
        var t = new ControlTemplate(typeof(Button)) { VisualTree = outer };
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, Res("Accent"), "focus"));
        t.Triggers.Add(focus);
        return t;
    }

    /// <summary>Rounded dark card holding a section's controls.</summary>
    public static Border Panel(UIElement child) => new()
    {
        CornerRadius = new CornerRadius(18),
        Background = Card,
        Padding = new Thickness(26, 22, 26, 22),
        Margin = new Thickness(0, 0, 0, 18),
        Child = child,
    };

    /// <summary>Channel logo, optically normalised to a target area; the name in bold until (or instead of) the logo.</summary>
    public static Grid Logo(Channel c, double area, double maxW, double maxH, double fontSize)
    {
        var host = new Grid();
        var text = new TextBlock { Text = c.Name, FontFamily = Display, FontWeight = FontWeights.Bold, FontSize = fontSize, Foreground = Res("Ink") };
        var name = new Viewbox
        {
            Child = text,
            StretchDirection = StretchDirection.DownOnly,
            MaxWidth = maxW,
            Margin = new Thickness(6, 0, 6, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        host.Children.Add(name);
        _ = Fill(host, name, c, area, maxW, maxH);
        return host;
    }

    static async Task Fill(Grid host, FrameworkElement name, Channel c, double area, double maxW, double maxH)
    {
        var logo = await LogoCache.GetAsync(c.Logo);
        if (logo is null) return;
        double r = logo.Image.PixelWidth / (double)Math.Max(1, logo.Image.PixelHeight);
        bool turn = c.Id == "arte" && r < 0.6;
        if (turn) r = 1 / r;
        double h = Math.Sqrt(area / r), w = h * r;
        if (w > maxW) { w = maxW; h = w / r; }
        if (h > maxH) { h = maxH; w = h * r; }
        var img = new Image { Source = logo.Image, Width = turn ? h : w, Height = turn ? w : h };
        if (turn) img.LayoutTransform = new RotateTransform(90);
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        name.Visibility = Visibility.Collapsed;
        host.Children.Add(OverlayWindow.LightAware(img, logo.Light));
    }

    public static DropShadowEffect Shadow => new() { BlurRadius = 34, ShadowDepth = 14, Direction = 270, Opacity = 0.5 };
}
