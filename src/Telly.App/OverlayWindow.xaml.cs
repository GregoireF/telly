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

public enum UiMode { Watching, Bandeau, Home, Radio, Guide, Help }

/// <summary>
/// The TV interface drawn over the video: Accueil, strip, guide, radio, help, dialogs and messages.
/// It holds the navigation state (category, focused tile) and asks MainWindow to play.
/// </summary>
public partial class OverlayWindow : Window
{
    const string StarData = "M12 17.3 6.2 20.5l1.1-6.5L2.6 9.4l6.5-.9L12 2.6l2.9 5.9 6.5.9-4.7 4.6 1.1 6.5z";
    // The accent colour chosen in Réglages (amber by default), set as the app resource "Accent" at start-up.
    static Brush Amber => (Brush)Application.Current.Resources["Accent"];

    readonly DispatcherTimer _hideBandeau = new() { Interval = TimeSpan.FromSeconds(6) };
    readonly DispatcherTimer _dwell = new() { Interval = TimeSpan.FromMilliseconds(900) };
    readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(15) };
    List<Channel> _channels = [];
    Channel? _playing;
    /// <summary>Category and focus, shared by the Accueil rows, the strip and the Guide (logic in Telly.Core).</summary>
    readonly RowNavigator _nav;

    public UiMode Mode { get; private set; } = UiMode.Watching;

    /// <summary>Play a channel; fullscreen=false keeps the Accueil open with the live preview.</summary>
    public event Action<Channel, bool>? PlayRequested;
    public event Action<UiMode>? ModeChanged;
    public event Action? HelpRequested;
    public event Action? SettingsRequested;
    /// <summary>A file, link or text was dropped on the TV (the overlay covers the whole screen, so it receives drops).</summary>
    public event Action<string>? Dropped;

    public OverlayWindow()
    {
        _nav = new RowNavigator(() => [.. VisibleCats], c => List(c), () => _playing?.Id);
        InitializeComponent();
        _chipTimer.Tick += (_, _) => HideChip();
        _hideBandeau.Tick += (_, _) => { _hideBandeau.Stop(); if (Mode == UiMode.Bandeau && _entry is null && !_muted) SetMode(UiMode.Watching); };
        _dwell.Tick += (_, _) =>
        {
            _dwell.Stop();
            var target = Mode == UiMode.Radio ? RadioFocused : Focused;
            if (target is Channel c && c.Id != _playing?.Id) PlayRequested?.Invoke(c, !ShowsPreview);
        };
        RPause.Click += (_, _) => PauseRequested?.Invoke();
        RTv.Click += (_, _) => BackToTv?.Invoke();
        RAide.Click += (_, _) => HelpRequested?.Invoke();
        GuideButton.Click += (_, _) => ShowGuide();
        HelpOpen.Click += (_, _) => HelpOpenRequested?.Invoke();
        HelpBack.Click += (_, _) => SetMode(_beforeHelp);
        _clock.Tick += (_, _) => { UpdateClock(); if (Mode == UiMode.Home && Focused is Channel f) RenderGuide(f); };
        Epg.Updated += () => Dispatcher.BeginInvoke(Render);
        _clock.Start(); UpdateClock();

        HelpButton.Click += (_, _) => HelpRequested?.Invoke();
        RHelp.Click += (_, _) => HelpRequested?.Invoke();
        PHelp.Click += (_, _) => HelpRequested?.Invoke();
        PRestart.Click += (_, _) => RestartRequested?.Invoke();
        RSecondary.Click += (_, _) => TroubleAction?.Invoke(_trouble);
        _weatherTimer.Tick += (_, _) => _ = RefreshWeatherAsync();
        _weatherTimer.Start();
        _ = RefreshWeatherAsync();
        SettingsButton.Click += (_, _) => SettingsRequested?.Invoke();
        WatchButton.Click += (_, _) => Watch();
        FavButton.Click += (_, _) => ToggleFavorite();
        Home.PreviewMouseWheel += OnHomeWheel;

        // Almost-transparent background (#01) makes the overlay hit-testable for drag and drop;
        // clicks outside buttons hand focus back to the TV window so the keyboard keeps working.
        DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Text) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files) foreach (var f in files) Dropped?.Invoke(f);
            else if (e.Data.GetData(DataFormats.UnicodeText) is string t && t.Length > 0) Dropped?.Invoke(t);
            else if (e.Data.GetData(DataFormats.Text) is string t2 && t2.Length > 0) Dropped?.Invoke(t2);
        };
        // Clicks must give the keyboard back to the TV window itself — not to the glass window, which is our Owner —
        // otherwise F1, Échap and the arrows stop working after the first click.
        // Queued after the click itself: if that click opened Quick Assist (Telly is now minimized), leave the keyboard to it.
        PreviewMouseUp += (_, _) => Dispatcher.BeginInvoke(GiveKeysToTv, DispatcherPriority.Input);
        Activated += (_, _) => Dispatcher.BeginInvoke(GiveKeysToTv, DispatcherPriority.Input);
        // A click on the bare picture while the strip shows closes it, like a remote's Back button.
        MouseLeftButtonUp += (_, e) => { if (Mode == UiMode.Bandeau && (e.OriginalSource == Stage || e.OriginalSource == Bandeau)) HideAll(); };
    }

    GlassWindow? _glass;
    Window? _tv;

    void GiveKeysToTv()
    {
        if (_tv is MainWindow main) main.ReclaimFocus();
        else if (_tv is { WindowState: not WindowState.Minimized }) _tv.Activate();
    }

    public void Follow(Window owner)
    {
        _tv = owner;
        // Owner chain TV → glass → overlay keeps the frosted panel between the video and the interface.
        _glass = new GlassWindow { Owner = owner };
        _glass.Show();
        Owner = _glass;
        owner.Activated += (_, _) => PlaceGlass();
        void Sync()
        {
            // A maximized window reports Left/Top = -8 (its restore frame); use where its client area really is.
            if (PresentationSource.FromVisual(owner) is { CompositionTarget: { } target })
            {
                var p = target.TransformFromDevice.Transform(owner.PointToScreen(new Point(0, 0)));
                Left = p.X; Top = p.Y;
            }
            else { Left = owner.Left; Top = owner.Top; }
            Width = owner.ActualWidth; Height = owner.ActualHeight;
            PlaceGlass();
        }
        owner.LocationChanged += (_, _) => Sync();
        owner.SizeChanged += (_, _) => Sync();
        owner.StateChanged += (_, _) => Dispatcher.BeginInvoke(Sync, DispatcherPriority.Background);
        Sync();
    }

    // ---------- Data ----------

    public void SetChannels(List<Channel> channels)
    {
        _channels = channels;
        _nav.EnsureNotEmpty();
        Render();
    }

    List<Channel> List(string cat) => Lineup.For(_channels, cat);
    IEnumerable<string> VisibleCats => Lineup.Visible(_channels);
    Channel? Focused => _nav.Focused;

    /// <summary>Called by MainWindow whenever playback switches (zap, number, start-up).</summary>
    public void SetCurrent(Channel c)
    {
        _playing = c;
        // While the viewer browses the Accueil or the Guide, the preview starting must not pull the focus elsewhere.
        _nav.Follow(c, browsing: ShowsPreview);
        Render();
    }

    // ---------- Modes ----------

    public void ShowHome() => SetMode(UiMode.Home);

    /// <summary>The strip over the live picture; hides itself after 5 s without a key.</summary>
    public void ShowBandeau()
    {
        _hideBandeau.Interval = TimeSpan.FromSeconds(5);
        SetMode(UiMode.Bandeau);
        _hideBandeau.Stop(); _hideBandeau.Start();
    }
    public void HideAll() => SetMode(UiMode.Watching);
    public bool TilesVisible => Mode != UiMode.Watching;

    void SetMode(UiMode m)
    {
        if (m == Mode && m != UiMode.Bandeau) return;
        var changed = m != Mode;
        Mode = m;
        if (changed && m == UiMode.Home) _nav.OpenHome(); // the Accueil always opens on its big hero
        Home.Visibility = m == UiMode.Home ? Visibility.Visible : Visibility.Collapsed;
        Bandeau.Visibility = m == UiMode.Bandeau ? Visibility.Visible : Visibility.Collapsed;
        PlaceToast();
        RadioScreen.Visibility = m == UiMode.Radio ? Visibility.Visible : Visibility.Collapsed;
        GuideScreen.Visibility = m == UiMode.Guide ? Visibility.Visible : Visibility.Collapsed;
        HelpScreen.Visibility = m == UiMode.Help ? Visibility.Visible : Visibility.Collapsed;
        if (m is UiMode.Home or UiMode.Guide or UiMode.Help or UiMode.Radio) HideSwitching();
        if (m == UiMode.Radio) StartEq(); else StopEq();
        if (m != UiMode.Bandeau) _hideBandeau.Stop();
        if (m != UiMode.Watching) HideChip();
        Render();
        if (changed) { Animate(m); ModeChanged?.Invoke(m); }
        PlaceGlass();
    }

    /// <summary>Puts the frosted glass exactly under the bottom strip while it shows; away otherwise.</summary>
    void PlaceGlass()
    {
        if (_glass is null) return;
        // One frosted pane at a time, under the element that needs it: dialog card > toast > bottom strip.
        FrameworkElement? target = DialogOpen ? (OverLive ? DialogCard : null)
            : Toast.Visibility == Visibility.Visible && Mode is UiMode.Watching or UiMode.Bandeau ? Toast
            : Mode == UiMode.Bandeau ? BStrip : null;
        if (target is null) { _glass.Place(null); return; }
        UpdateLayout();
        var r = target.TransformToAncestor(this).TransformBounds(new Rect(0, 0, target.ActualWidth, target.ActualHeight));
        r.Offset(Left, Top);
        var scale = r.Width / Math.Max(1, target.ActualWidth);
        var radius = target == BStrip ? 0 : ((target as Border)?.CornerRadius.TopLeft ?? 0) * scale;
        _glass.Place(r, radius);
    }

    /// <summary>Gentle entrances, Google TV style: the Accueil fades in and rises a little, the strip slides up.</summary>
    void Animate(UiMode m)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        if (m == UiMode.Home)
        {
            Home.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
            var t = new TranslateTransform();
            Home.RenderTransform = t;
            t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(18, 0, TimeSpan.FromMilliseconds(320)) { EasingFunction = ease });
        }
        else if (m == UiMode.Bandeau)
        {
            var t = new TranslateTransform();
            BStrip.RenderTransform = t;
            t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(40, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
            BStrip.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
        }
    }

    /// <summary>Where the live preview sits on screen, in this window's coordinates (device-independent pixels).</summary>
    public Point PreviewScreenTopLeft => PreviewSlot.PointToScreen(new Point(0, 0));
    public Rect PreviewRect
    {
        get
        {
            UpdateLayout(); // the screen may have just become visible: lay it out before measuring
            var slot = Mode == UiMode.Guide ? GuideSlot : PreviewSlot;
            return slot.TransformToAncestor(this).TransformBounds(new Rect(0, 0, slot.Width, slot.Height));
        }
    }

    /// <summary>Screens that show the live picture in a window (Accueil, Guide) rather than full screen.</summary>
    public bool ShowsPreview => Mode is UiMode.Home or UiMode.Guide;

    // ---------- Keyboard (arrows, OK, F) ----------

    public bool HandleKey(Key key)
    {
        if (DialogOpen) return HandleDialogKey(key);
        if (key == Key.G && Mode is not (UiMode.Help or UiMode.Guide)) { ShowGuide(); return true; } // in the Guide, G is a letter of a search
        if (Mode == UiMode.Radio) return HandleRadioKey(key);
        if (Mode == UiMode.Guide) return HandleGuideKey(key);
        if (Mode == UiMode.Help)
        {
            if (key == Key.Enter) { HelpOpenRequested?.Invoke(); return true; }
            if (key is Key.Escape or Key.Back or Key.F1) { SetMode(_beforeHelp); return true; }
            return true;
        }
        switch (Mode)
        {
            case UiMode.Home:
                switch (key)
                {
                    case Key.Left: MoveFocus(-1); return true;
                    case Key.Right: MoveFocus(+1); return true;
                    case Key.Up: MoveRow(-1); return true;
                    case Key.Down: MoveRow(+1); return true;
                    case Key.Enter: Watch(); return true;
                    case Key.F: ToggleFavorite(); return true;
                    case Key.Back: SetMode(UiMode.Watching); return true;
                }
                break;
            default: // Watching or Bandeau
                switch (key)
                {
                    // ◀ ▶ zap to the previous / next channel of the current category (after a short pause, so fast presses
                    // skip). Over the picture only the small card shows; inside the open strip, the focus moves in it.
                    case Key.Left or Key.PageUp: Zap(-1); return true;
                    case Key.Right or Key.PageDown: Zap(+1); return true;
                    // ▲ ▼ change category (the first press only shows the strip); nothing plays until ◀ ▶ or OK.
                    case Key.Up or Key.Down:
                        {
                            var shown = Mode == UiMode.Bandeau;
                            ShowBandeau();
                            if (shown) MoveCat(key == Key.Up ? -1 : +1);
                            return true;
                        }
                    case Key.Enter:
                        if (Mode == UiMode.Bandeau && Focused is Channel c) { _dwell.Stop(); PlayRequested?.Invoke(c, true); }
                        ShowBandeau();
                        return true;
                    case Key.Space or Key.Escape: SetMode(UiMode.Home); return true;
                }
                break;
        }
        return false;
    }

    void Zap(int d)
    {
        if (Mode == UiMode.Bandeau) { ShowBandeau(); MoveFocus(d); return; }
        MoveFocus(d);
        if (Focused is Channel c) ShowChip(c);
    }

    readonly DispatcherTimer _chipTimer = new() { Interval = TimeSpan.FromSeconds(3) };

    /// <summary>Zapping card over the picture: number, name and the programme on now, for 3 s.</summary>
    public void ShowChip(Channel c)
    {
        if (Mode != UiMode.Watching) return;
        ChipNum.Text = c.Badge;
        ChipName.Text = c.Name;
        ChipNow.Text = NowLabel(c);
        ChipNow.Visibility = ChipNow.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (Chip.Visibility != Visibility.Visible)
        {
            Chip.Visibility = Visibility.Visible;
            Chip.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        }
        TextScale.Apply(Chip);
        _chipTimer.Stop();
        _chipTimer.Start();
    }

    void HideChip()
    {
        _chipTimer.Stop();
        Chip.BeginAnimation(OpacityProperty, null);
        Chip.Visibility = Visibility.Collapsed;
    }

    void MoveFocus(int d)
    {
        if (List(_nav.Cat).Count == 0) return;
        _nav.MoveFocus(d);
        Render();
        RestartDwell();
    }

    /// <summary>Strip and Guide: the category wraps round; nothing plays until ◀ ▶ or OK.</summary>
    void MoveCat(int d)
    {
        _nav.MoveCat(d);
        Render();
    }

    /// <summary>Accueil ▲ ▼ (and the mouse wheel): previous / next row, Google TV style.</summary>
    void MoveRow(int d)
    {
        if (!_nav.MoveRow(d)) return;
        Render();
        RestartDwell();
    }

    void RestartDwell() { _dwell.Stop(); _dwell.Start(); if (Mode == UiMode.Bandeau) { _hideBandeau.Stop(); _hideBandeau.Start(); } }

    void Watch()
    {
        _dwell.Stop();
        if (Focused is Channel c) PlayRequested?.Invoke(c, true);
        SetMode(UiMode.Watching);
    }

    void ToggleFavorite()
    {
        if (Focused is not Channel c) return;
        Favorites.Toggle(c);
        _nav.Clamp();
        Render();
    }

    // ---------- Rendering ----------

    void UpdateClock()
    {
        var now = DateTime.Now;
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        HomeClock.Text = now.ToString("HH:mm", fr);
        HomeDate.Text = now.ToString("dddd d MMMM", fr);
    }

    void Render()
    {
        if (_channels.Count == 0) return;
        if (Mode == UiMode.Home) RenderHome();
        else if (Mode == UiMode.Bandeau) RenderBandeau();
        else if (Mode == UiMode.Radio) RenderRadio();
        else if (Mode == UiMode.Guide) RenderGuideScreen();
        TextScale.Apply(Stage);
        Interaction.Apply(Stage);
    }

    static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }
}
