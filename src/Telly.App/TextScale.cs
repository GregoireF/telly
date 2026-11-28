using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Telly;

/// <summary>
/// "Taille du texte" (Réglages): normal ×1, grand ×1.15, très grand ×1.3. Every TextBlock under a root is scaled
/// from its design size, remembered the first time it is seen, so applying it again never compounds.
/// </summary>
public static class TextScale
{
    static readonly ConditionalWeakTable<TextBlock, StrongBox<double>> Base = new();

    public static void Apply(DependencyObject root)
    {
        var k = Prefs.Current.TextScale;
        if (k is < 0.9 or > 1.6) k = 1;
        Walk(root, k);
    }

    static void Walk(DependencyObject d, double k)
    {
        if (d is TextBlock t)
        {
            var b = Base.GetValue(t, x => new StrongBox<double>(x.FontSize));
            var want = Math.Round(b.Value * k, 1);
            if (Math.Abs(t.FontSize - want) > 0.05) t.FontSize = want;
        }
        int n = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetChildrenCount(d) : 0;
        for (int i = 0; i < n; i++) Walk(VisualTreeHelper.GetChild(d, i), k);
    }
}
