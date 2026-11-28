using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Telly;

/// <summary>
/// Hover and click feedback everywhere, applied to every clickable element (hand cursor) under a root:
/// hover grows it a little and lifts it, pressing shrinks it slightly, release springs back. It works on top of
/// the focus zoom (a focused tile at ×1.06 hovers to ×1.06×1.04), and is attached once per element.
/// </summary>
public static class Interaction
{
    sealed class State { public bool Over; }
    static readonly ConditionalWeakTable<FrameworkElement, State> Attached = new();
    static readonly IEasingFunction Ease = new CubicEase { EasingMode = EasingMode.EaseOut };
    const double Hover = 1.04, Press = 0.97;

    public static void Apply(DependencyObject root) => Walk(root);

    static void Walk(DependencyObject d)
    {
        if (d is FrameworkElement fe && fe.Cursor == Cursors.Hand && fe.IsHitTestVisible) Attach(fe);
        int n = d is Visual ? VisualTreeHelper.GetChildrenCount(d) : 0;
        for (int i = 0; i < n; i++) Walk(VisualTreeHelper.GetChild(d, i));
    }

    static void Attach(FrameworkElement e)
    {
        if (Attached.TryGetValue(e, out _)) return;
        // Only plain or scale transforms: elements moved by a translate animation (strips, rails) are left alone.
        if (e.RenderTransform is not (ScaleTransform or MatrixTransform { Matrix.IsIdentity: true }) && e.RenderTransform != Transform.Identity) return;
        var st = new State();
        Attached.Add(e, st);
        e.RenderTransformOrigin = new Point(0.5, 0.5);

        ScaleTransform Scale()
        {
            if (e.RenderTransform is ScaleTransform s && !s.IsFrozen) return s;
            var t = new ScaleTransform(1, 1);
            e.RenderTransform = t;
            return t;
        }
        void To(double v, int ms)
        {
            var s = Scale();
            var a = new DoubleAnimation(v, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Ease };
            s.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }

        // The resting size is the transform's *base* value (1, or 1.06 for a focused tile), never the animated one:
        // reading the live value mid-animation made fast in/out hovers compound into an ever-growing tile.
        double Rest() => (double)Scale().GetAnimationBaseValue(ScaleTransform.ScaleXProperty);
        e.MouseEnter += (_, _) => { st.Over = true; To(Rest() * Hover, 140); };
        e.MouseLeave += (_, _) => { st.Over = false; To(Rest(), 180); };
        e.PreviewMouseLeftButtonDown += (_, _) => To(Rest() * Press, 90);
        e.PreviewMouseLeftButtonUp += (_, _) => To(Rest() * (st.Over ? Hover : 1), 160);
    }
}
