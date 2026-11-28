using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Telly.UiKit;

namespace Telly;

public enum SettingsAction { None, ManageChannels, FranceTvLogin, RerunSetup, Help, Uninstall }

/// <summary>
/// Réglages (key R or the gear button): Fond et couleurs, Taille du texte,
/// Mes chaînes, Son et qualité, Météo et heure, Listes ajoutées, Compte France TV, Démarrage, Aide et diagnostic.
/// Every change is saved at once in Prefs. A changed accent needs a restart (handled by the caller).
/// </summary>
public partial class SettingsWindow : Window
{
    static readonly (string Id, string Label)[] Sections =
    [
        ("fond", "Fond et couleurs"), ("texte", "Taille du texte"), ("chaines", "Mes chaînes"), ("son", "Son et qualité"),
        ("meteo", "Météo et heure"), ("listes", "Listes ajoutées"), ("francetv", "Compte France TV"), ("demarrage", "Démarrage"), ("aide", "Aide et diagnostic"),
    ];

    // Stroke icons (24×24 box) for the section menu.
    static readonly Dictionary<string, string> Icons = new()
    {
        ["fond"] = "M3 5h18v14H3z M3 16l5-5 4 4 3-3 6 6 M15.5,8 A1.5,1.5 0 1 1 15.49,8 Z",
        ["texte"] = "M4 19l5-14h1l5 14 M6 14h8 M16 19l2.5-7h.5l2.5 7 M17 16.5h4",
        ["chaines"] = "M3 7h18v12H3z M8 3l4 4 4-4",
        ["son"] = "M4 9h4l5-4v14l-5-4H4z M16.5 8.5a5 5 0 0 1 0 7 M19 6a8.5 8.5 0 0 1 0 12",
        ["meteo"] = "M12,8 A4,4 0 1 1 11.99,8 Z M12 2v2M12 20v2M2 12h2M20 12h2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4",
        ["listes"] = "M4 6h11 M4 12h11 M4 18h7 M18 14v8 M14 18h8",
        ["francetv"] = "M12,4 A4,4 0 1 1 11.99,4 Z M4 21c0-4 3.6-7 8-7s8 3 8 7",
        ["demarrage"] = "M12 3v9 M6.3 6.3a8 8 0 1 0 11.4 0",
        ["aide"] = "M12,3 A9,9 0 1 1 11.99,3 Z M9.5 9a2.5 2.5 0 1 1 3.5 2.3c-.6.3-1 .9-1 1.6V14 M12,17 L12,18",
    };

    readonly List<Channel> _channels;
    readonly string _startAccent = Prefs.Current.Accent;
    string _sec = "fond";
    public SettingsAction Action { get; private set; }
    public bool NeedsRestart => Prefs.Current.Accent != _startAccent;
    public bool ListsChanged { get; private set; }

    public SettingsWindow(List<Channel> channels, string? section = null)
    {
        InitializeComponent();
        _channels = channels;
        if (section is not null) _sec = section;
        var snap = Path.Combine(Path.GetTempPath(), "telly-backdrop.jpg");
        Bg.Source = Prefs.Current.Background == "direct" && File.Exists(snap) ? LoadFile(snap) : Landscape(Prefs.Current.Background);
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        Clock.Text = DateTime.Now.ToString("HH:mm", fr);
        Meta.Text = DateTime.Now.ToString("dddd d MMMM", fr);
        PreviewKeyDown += OnKey;
        Loaded += (_, _) => { Render(); FocusNav(); };
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Escape or Key.R && Keyboard.FocusedElement is not TextBox) { Close(); e.Handled = true; return; }
        // ▲▼ move between sections while the focus is in the left menu.
        if (e.Key is Key.Up or Key.Down && Nav.IsKeyboardFocusWithin)
        {
            var i = Array.FindIndex(Sections, s => s.Id == _sec);
            i = Math.Clamp(i + (e.Key == Key.Down ? 1 : -1), 0, Sections.Length - 1);
            _sec = Sections[i].Id;
            Render(); FocusNav();
            e.Handled = true;
        }
        else if (e.Key == Key.Right && Nav.IsKeyboardFocusWithin) { Body.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); e.Handled = true; }
    }

    void FocusNav() => Dispatcher.BeginInvoke(() => (Nav.Children.OfType<Button>().FirstOrDefault(b => (string)b.Tag == _sec))?.Focus(), DispatcherPriority.Input);

    void Render()
    {
        Nav.Children.Clear();
        foreach (var (id, label) in Sections)
        {
            bool on = id == _sec;
            var content = new DockPanel { LastChildFill = false, Width = 270 };
            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(Icons[id]),
                Width = 22,
                Height = 22,
                Stretch = Stretch.Uniform,
                StrokeThickness = 2,
                Stroke = on ? Res("Ink") : Res("Accent"),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            DockPanel.SetDock(icon, Dock.Left);
            content.Children.Add(icon);
            var t = Text(label, on ? 21 : 20, on, on ? Res("Ink") : Soft);
            t.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(t, Dock.Left);
            content.Children.Add(t);
            if (on) { var arrow = Text("▶", 20, false, Res("Accent")); DockPanel.SetDock(arrow, Dock.Right); content.Children.Add(arrow); }
            var b = new Button { Content = content, Tag = id, Height = 54, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(18, 0, 18, 0), HorizontalContentAlignment = HorizontalAlignment.Left };
            b.Template = Template(on ? Res("Fg") : Brushes.Transparent, Brushes.Transparent, 0, 16);
            var sec = id;
            b.Click += (_, _) => { _sec = sec; Render(); FocusNav(); };
            Nav.Children.Add(b);
        }

        Body.Children.Clear();
        Body.Children.Add(new TextBlock { Text = Sections.First(s => s.Id == _sec).Label, FontFamily = Display, FontWeight = FontWeights.Bold, FontSize = 40, Margin = new Thickness(0, 0, 0, 20) });
        switch (_sec)
        {
            case "fond": RenderFond(); break;
            case "texte": RenderTexte(); break;
            case "chaines": RenderChaines(); break;
            case "son": RenderSon(); break;
            case "meteo": RenderMeteo(); break;
            case "listes": RenderListes(); break;
            case "francetv": RenderFranceTv(); break;
            case "demarrage": RenderDemarrage(); break;
            case "aide": RenderAide(); break;
        }
        Scroll.ScrollToTop();
        TextScale.Apply(Stage);
        Interaction.Apply(Stage);
    }

    /// <summary>A paragraph of the content column: same text style, with a steady gap below it.</summary>
    static TextBlock P(string s, double size, bool bold = false, Brush? fg = null) { var t = Text(s, size, bold, fg); t.Margin = new Thickness(0, 0, 0, 12); return t; }

    static void Save() => Prefs.Current.Save();

    // ---------- Fond et couleurs ----------

    void RenderFond()
    {
        Body.Children.Add(P("Fond de l'accueil", 22, true));
        var grid = new UniformGrid { Columns = 4, Margin = new Thickness(0, 14, -16, 0) };
        var snap = Path.Combine(Path.GetTempPath(), "telly-backdrop.jpg");
        foreach (var (id, label) in new[] { ("direct", "Image du direct"), ("collines", "Collines"), ("montagnes", "Montagnes"), ("foret", "Forêt") })
        {
            bool on = Prefs.Current.Background == id;
            var img = new Image { Source = id == "direct" ? (File.Exists(snap) ? LoadFile(snap) : Landscape("collines")) : Landscape(id), Stretch = Stretch.UniformToFill };
            if (id == "direct") img.Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 10 };
            var thumb = new Border { Height = 120, CornerRadius = new CornerRadius(16), ClipToBounds = true, Child = img, Background = Idle };
            var stack = new StackPanel();
            stack.Children.Add(new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(4), BorderBrush = on ? Res("Accent") : Brushes.Transparent, Child = thumb });
            stack.Children.Add(Text(label, 18, true));
            var b = new Button { Content = stack, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 16, 0), Padding = new Thickness(0) };
            b.Template = Template(Brushes.Transparent, Brushes.Transparent, 0, 18);
            var v = id;
            b.Click += (_, _) => { Prefs.Current.Background = v; Save(); Bg.Source = v == "direct" && File.Exists(snap) ? LoadFile(snap) : Landscape(v); Render(); };
            grid.Children.Add(b);
        }
        Body.Children.Add(grid);

        Body.Children.Add(new TextBlock { Text = "Couleur des repères", FontFamily = Display, FontWeight = FontWeights.Bold, FontSize = 28, Margin = new Thickness(0, 26, 0, 14) });
        var row = new WrapPanel();
        foreach (var (hex, label) in new[] { ("#FFB020", "Ambre"), ("#38BDF8", "Bleu"), ("#4ADE80", "Vert"), ("#F472B6", "Rose") })
        {
            var sw = new StackPanel { Orientation = Orientation.Horizontal };
            sw.Children.Add(new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Background = (Brush)new BrushConverter().ConvertFromString(hex)!, Margin = new Thickness(0, 0, 12, 0) });
            sw.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            var h = hex;
            row.Children.Add(Choice(sw, Prefs.Current.Accent == hex, () => { Prefs.Current.Accent = h; Save(); Render(); }, 64));
        }
        Body.Children.Add(row);
        if (NeedsRestart) Body.Children.Add(P("Telly redémarrera en quittant les réglages pour appliquer la couleur.", 17, false, Res("Accent")));
    }

    // ---------- Taille du texte ----------

    void RenderTexte()
    {
        var row = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -12, 0) };
        foreach (var (k, label, sample) in new[] { (1.0, "Normal", 34.0), (1.15, "Grand", 44.0), (1.3, "Très grand", 56.0) })
        {
            var s = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            s.Children.Add(new TextBlock { Text = "Aa", FontFamily = Display, FontWeight = FontWeights.Bold, FontSize = sample, HorizontalAlignment = HorizontalAlignment.Center });
            s.Children.Add(new TextBlock { Text = label, FontSize = 19, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center });
            var v = k;
            row.Children.Add(Choice(s, Math.Abs(Prefs.Current.TextScale - k) < 0.01, () => { Prefs.Current.TextScale = v; Save(); Render(); }, 120));
        }
        Body.Children.Add(row);
        var k2 = Prefs.Current.TextScale;
        var prev = new StackPanel { Orientation = Orientation.Horizontal };
        prev.Children.Add(new TextBlock { Text = "13", FontFamily = Display, FontWeight = FontWeights.Bold, FontSize = 40, Foreground = Res("Accent"), Margin = new Thickness(0, 0, 20, 0), VerticalAlignment = VerticalAlignment.Center });
        var names = new StackPanel();
        names.Children.Add(new TextBlock { Text = "BFMTV", FontFamily = Display, FontWeight = FontWeights.Bold, FontSize = 30 });
        names.Children.Add(new TextBlock { Text = "Aperçu : voici la taille des textes dans Telly.", FontSize = 18, Foreground = Soft });
        prev.Children.Add(names);
        Body.Children.Add(UiKit.Panel(prev));
    }

    // ---------- Mes chaînes ----------

    void RenderChaines()
    {
        var hidden = Prefs.Current.Hidden.Count;
        Body.Children.Add(P("Choisir vos favoris, changer leur ordre, masquer les chaînes que vous ne regardez pas.", 22, false, Soft));
        Body.Children.Add(P($"{Favorites.Ids.Count} favoris · {hidden} chaîne{(hidden > 1 ? "s" : "")} masquée{(hidden > 1 ? "s" : "")}", 18, false, Muted));
        var b = UiKit.Action("Gérer mes chaînes", () => { Action = SettingsAction.ManageChannels; Close(); }, height: 68);
        b.Margin = new Thickness(0, 22, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Left;
        Body.Children.Add(b);
    }

    // ---------- Son et qualité ----------

    void RenderSon()
    {
        var vol = new StackPanel();
        vol.Children.Add(Text("Volume au démarrage", 22, true));
        var line = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
        var value = Text(Prefs.Current.StartVolume.ToString(), 26, true, null, true);
        value.Width = 56; value.TextAlignment = TextAlignment.Right;
        DockPanel.SetDock(value, Dock.Right);
        line.Children.Add(value);
        var minus = UiKit.Action("−", () => { Prefs.Current.StartVolume = Math.Max(0, Prefs.Current.StartVolume - 10); Save(); Render(); }, false, 52);
        var plus = UiKit.Action("+", () => { Prefs.Current.StartVolume = Math.Min(100, Prefs.Current.StartVolume + 10); Save(); Render(); }, false, 52);
        DockPanel.SetDock(minus, Dock.Left); DockPanel.SetDock(plus, Dock.Right);
        line.Children.Add(plus); line.Children.Add(minus);
        var track = new Grid { Height = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 18, 0) };
        track.Children.Add(new Border { CornerRadius = new CornerRadius(7), Background = new SolidColorBrush(Color.FromArgb(0x24, 255, 255, 255)) });
        var fill = new Border { CornerRadius = new CornerRadius(7), Background = Res("Accent"), HorizontalAlignment = HorizontalAlignment.Left };
        track.Children.Add(fill);
        track.SizeChanged += (_, _) => fill.Width = track.ActualWidth * Prefs.Current.StartVolume / 100.0;
        line.Children.Add(track);
        vol.Children.Add(line);
        Body.Children.Add(UiKit.Panel(vol));

        var q = new StackPanel();
        q.Children.Add(Text("Qualité de l'image", 22, true));
        var row = new UniformGrid { Columns = 3, Margin = new Thickness(0, 14, -12, 0) };
        foreach (var (id, label, sub) in new[] { ("auto", "Automatique", "s'adapte à la connexion"), ("moyenne", "Moyenne", "moins de données"), ("eco", "Économie", "connexion faible") })
        {
            var s = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            s.Children.Add(new TextBlock { Text = label, FontSize = 20, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center });
            s.Children.Add(new TextBlock { Text = sub, FontSize = 15, Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Center });
            var v = id;
            row.Children.Add(Choice(s, Prefs.Current.Quality == id, () => { Prefs.Current.Quality = v; Save(); Render(); }, 76));
        }
        q.Children.Add(row);
        Body.Children.Add(UiKit.Panel(q));
    }

    // ---------- Météo et heure ----------

    void RenderMeteo()
    {
        var p = new StackPanel();
        p.Children.Add(Text("Votre ville", 22, true));
        var box = new TextBox
        {
            Text = Prefs.Current.City,
            Height = 64,
            FontSize = 22,
            Padding = new Thickness(16, 0, 16, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x0F, 0x12)),
            Foreground = Res("Fg"),
            CaretBrush = Res("Accent"),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x3D, 0x46)),
            BorderThickness = new Thickness(2),
            Margin = new Thickness(0, 12, 0, 12)
        };
        System.Windows.Automation.AutomationProperties.SetName(box, "Votre ville");
        var sugg = new WrapPanel();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        timer.Tick += async (_, _) =>
        {
            timer.Stop();
            var text = box.Text.Trim();
            sugg.Children.Clear();
            if (text.Length < 2 || text == Prefs.Current.City) return;
            foreach (var city in (await Weather.SearchAsync(text)).Take(4))
            {
                var c = city;
                sugg.Children.Add(Choice(city.Region.Length > 0 ? $"{city.Name} · {city.Region}" : city.Name, false, () =>
                {
                    Prefs.Current.City = c.Name; Prefs.Current.Latitude = c.Latitude; Prefs.Current.Longitude = c.Longitude; Save(); Render();
                }, 56));
            }
        };
        box.TextChanged += (_, _) => { timer.Stop(); timer.Start(); };
        p.Children.Add(box);
        p.Children.Add(sugg);
        p.Children.Add(Text("Météo fournie par Open-Meteo, sans compte. Seule la ville est envoyée.", 17, false, Muted));
        Body.Children.Add(UiKit.Panel(p));
        var row = new WrapPanel();
        row.Children.Add(Choice("Heure + date + météo", Prefs.Current.ShowWeather, () => { Prefs.Current.ShowWeather = true; Save(); Render(); }, 64));
        row.Children.Add(Choice("Heure et date seules", !Prefs.Current.ShowWeather, () => { Prefs.Current.ShowWeather = false; Save(); Render(); }, 64));
        Body.Children.Add(row);
    }

    // ---------- Listes ajoutées (import M3U) ----------

    void RenderListes()
    {
        var add = new StackPanel();
        add.Children.Add(Text("Ajouter une liste ou une chaîne", 22, true));
        add.Children.Add(Text("Collez le lien (ou glissez un fichier .m3u sur la télé). La liste est gardée pour toujours sur cet ordinateur.", 17, false, Muted));
        var line = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
        var box = new TextBox
        {
            Height = 64,
            FontSize = 20,
            Padding = new Thickness(16, 0, 16, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.FromRgb(0x0E, 0x0F, 0x12)),
            Foreground = Res("Fg"),
            CaretBrush = Res("Accent"),
            BorderBrush = Res("Accent"),
            BorderThickness = new Thickness(2)
        };
        if (Clipboard.ContainsText() && Clipboard.GetText().Trim() is { } clip && (clip.StartsWith("http", StringComparison.Ordinal) || clip.StartsWith("#EXTM3U", StringComparison.Ordinal))) box.Text = clip;
        var status = Text("", 18, false, Soft);
        var go = UiKit.Action("Ajouter", async () =>
        {
            if (box.Text.Trim().Length == 0) return;
            status.Text = "Ajout…";
            try { var (n, name) = await UserLists.AddAsync(box.Text); ListsChanged = true; status.Text = $"{n} chaînes ajoutées depuis « {name} »."; box.Text = ""; RenderListesList(); }
            catch (Exception ex) { status.Text = "Impossible : " + ex.Message; }
        });
        go.Margin = new Thickness(12, 0, 0, 0);
        DockPanel.SetDock(go, Dock.Right);
        line.Children.Add(go);
        line.Children.Add(box);
        add.Children.Add(line);
        status.Margin = new Thickness(0, 10, 0, 0);
        add.Children.Add(status);
        Body.Children.Add(UiKit.Panel(add));
        _listesHost = new StackPanel();
        Body.Children.Add(_listesHost);
        RenderListesList();
    }

    StackPanel? _listesHost;

    void RenderListesList()
    {
        if (_listesHost is null) return;
        _listesHost.Children.Clear();
        var sources = UserLists.Sources();
        if (sources.Count == 0) { _listesHost.Children.Add(Text("Aucune liste ajoutée pour l'instant.", 18, false, Muted)); return; }
        foreach (var s in sources)
        {
            var row = new DockPanel();
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(actions, Dock.Right);
            var src = s;
            actions.Children.Add(UiKit.Action("Retirer", () => { UserLists.Remove(src.Id); ListsChanged = true; RenderListesList(); }, false, 52));
            row.Children.Add(actions);
            var info = new StackPanel();
            info.Children.Add(Text(s.Name, 20, true));
            info.Children.Add(Text((s.Url is null ? "fichier ou texte collé" : "lien, mis à jour à chaque démarrage") + $" · ajoutée le {s.AddedAt:d MMMM yyyy}", 16, false, Muted));
            row.Children.Add(info);
            _listesHost.Children.Add(UiKit.Panel(row));
        }
        var export = UiKit.Action("Enregistrer ma TV sur le Bureau (pour la partager)", () =>
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Ma TV Telly.m3u");
            UserLists.Export(_channels, path);
            MessageBox.Show(this, "Enregistré sur le Bureau : « Ma TV Telly.m3u ».", "Telly");
        }, false);
        export.HorizontalAlignment = HorizontalAlignment.Left;
        _listesHost.Children.Add(export);
        TextScale.Apply(_listesHost);
    }

    // ---------- Compte France TV ----------

    void RenderFranceTv()
    {
        Body.Children.Add(P("France 2, France 3, France 4 et France 5 se regardent sur le site officiel france.tv, qui demande un compte gratuit.", 22, false, Soft));
        Body.Children.Add(P("Connectez-vous une seule fois : Telly garde la connexion pour les fois suivantes.", 18, false, Muted));
        var b = UiKit.Action("Se connecter à France TV", () => { Action = SettingsAction.FranceTvLogin; Close(); }, height: 68);
        b.Margin = new Thickness(0, 22, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Left;
        Body.Children.Add(b);
    }

    // ---------- Démarrage ----------

    void RenderDemarrage()
    {
        Body.Children.Add(P("Ouvrir Telly quand l'ordinateur s'allume", 22, true));
        var row = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
        row.Children.Add(Choice("Oui, toujours", Prefs.Current.AutoStart, () => { Prefs.Current.AutoStart = true; Save(); Prefs.ApplyAutoStart(true); Render(); }, 76, 220));
        row.Children.Add(Choice("Non", !Prefs.Current.AutoStart, () => { Prefs.Current.AutoStart = false; Save(); Prefs.ApplyAutoStart(false); Render(); }, 76, 220));
        Body.Children.Add(row);
        var again = UiKit.Action("Revoir l'accueil de bienvenue", () => { Action = SettingsAction.RerunSetup; Close(); }, false);
        again.Margin = new Thickness(0, 22, 0, 0); again.HorizontalAlignment = HorizontalAlignment.Left;
        Body.Children.Add(again);
    }

    // ---------- Aide et diagnostic ----------

    void RenderAide()
    {
        Body.Children.Add(P("Un souci ? Votre proche peut prendre la main à distance.", 22, false, Soft));
        var help = UiKit.Action("Demander de l'aide (F1)", () => { Action = SettingsAction.Help; Close(); }, height: 68);
        help.Margin = new Thickness(0, 18, 0, 24); help.HorizontalAlignment = HorizontalAlignment.Left;
        Body.Children.Add(help);
        var diag = new StackPanel();
        diag.Children.Add(Text("Pour votre proche", 20, true));
        var version = typeof(SettingsWindow).Assembly.GetName().Version?.ToString(3) ?? "?";
        var log = Path.Combine(Settings.Dir, "diagnostic.log");
        diag.Children.Add(new TextBlock
        {
            FontFamily = new FontFamily("Consolas"),
            FontSize = 15,
            Foreground = Muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 0),
            Text = $"Telly {version} · Windows {Environment.OSVersion.Version}\n{_channels.Count} chaînes · {UserLists.Sources().Count} liste(s) ajoutée(s)\n" +
                   $"Réglages : {Path.Combine(Settings.Dir, "prefs.json")}\nJournal : {(File.Exists(log) ? log : "aucun problème enregistré")}"
        });
        Body.Children.Add(UiKit.Panel(diag));

        // Quiet on purpose (secondary style, last on the page): two confirmations follow on the TV screen.
        var remove = UiKit.Action("Désinstaller Telly…", () => { Action = SettingsAction.Uninstall; Close(); }, false);
        remove.Margin = new Thickness(0, 28, 0, 0); remove.HorizontalAlignment = HorizontalAlignment.Left;
        Body.Children.Add(remove);
    }

    // ---------- helpers ----------

    static BitmapSource Landscape(string key)
    {
        var file = key switch { "montagnes" => "montagnes.jpg", "foret" => "foret.jpg", _ => "collines.jpg" };
        return new BitmapImage(new Uri($"pack://application:,,,/Images/{file}"));
    }

    static BitmapSource? LoadFile(string path)
    {
        try
        {
            var img = new BitmapImage();
            img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad; img.StreamSource = new MemoryStream(File.ReadAllBytes(path)); img.EndInit(); img.Freeze();
            return img;
        }
        catch (Exception ex) when (Expected.Disk(ex) || ex is NotSupportedException) { return null; }
    }
}
