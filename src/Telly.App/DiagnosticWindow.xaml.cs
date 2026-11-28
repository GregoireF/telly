using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Telly.UiKit;

namespace Telly;

/// <summary>
/// "Diagnostic (aidant)", Ctrl+Maj+D: checks every Telly channel the way the player would (broadcaster API, then
/// the stream answers), measures the connection, and gives a report to copy for the helper. Nothing is sent anywhere.
/// </summary>
public partial class DiagnosticWindow : Window
{
    sealed record Result(Channel Channel, bool Ok, string State, string Source);

    static readonly HttpClient Http = Net.Client(TimeSpan.FromSeconds(10));
    static readonly Brush Green = new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80));

    readonly List<Channel> _channels;
    readonly int _cuts;
    readonly List<Result> _results = [];
    string _speed = "mesure…";
    bool _running;

    public DiagnosticWindow(List<Channel> channels, int cutsToday)
    {
        InitializeComponent();
        _channels = channels.Where(c => c.SourceClass != "user-import").ToList();
        _cuts = cutsToday;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape || (e.Key == Key.D && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))) { Close(); e.Handled = true; } };
        var run = UiKit.Action("Relancer l'auto-test", () => _ = RunAsync());
        var journal = UiKit.Action("Journal (30 jours)", ShowJournal, primary: false);
        var copy = UiKit.Action("Copier le rapport", CopyReport, primary: false);
        foreach (var b in new[] { run, journal, copy }) { b.Height = 56; b.Margin = new Thickness(0, 0, 0, 10); b.HorizontalAlignment = HorizontalAlignment.Stretch; Actions.Children.Add(b); }
        Actions.Children.Add(Text("Ouvert avec Ctrl+Maj+D. Rien n'est envoyé sur internet.", 15, false, new SolidColorBrush(Color.FromRgb(0x8E, 0x8E, 0x96))));
        Loaded += (_, _) => { RenderFacts(); _ = RunAsync(); _ = MeasureAsync(); };
    }

    void RenderFacts()
    {
        Facts.Children.Clear();
        var listFile = Path.Combine(AppContext.BaseDirectory, "channels.json");
        void Fact(string k, string v)
        {
            var d = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var val = Text(v, 17); DockPanel.SetDock(val, Dock.Right); val.TextWrapping = TextWrapping.NoWrap;
            d.Children.Add(val); d.Children.Add(Text(k, 17, false, Muted));
            Facts.Children.Add(d);
        }
        Fact("Version", typeof(DiagnosticWindow).Assembly.GetName().Version?.ToString(3) ?? "?");
        Fact("Liste des chaînes", File.Exists(listFile) ? File.GetLastWriteTime(listFile).ToString("d MMM yyyy") : "?");
        Fact("Débit mesuré", _speed);
        Fact("Coupures aujourd'hui", Math.Max(_cuts, Journal.Summary(1)[0].Cuts).ToString());
        Fact("Qualité max (PC)", $"{Quality.PcMaxHeight}p");
        if (Owner is MainWindow { LastPicture.Length: > 0 } tv) Fact("Image du direct", tv.LastPicture);
        Fact("Windows", Environment.OSVersion.Version.Build >= 22000 ? "11" : "10");
        TextScale.Apply(Stage);
    }

    async Task MeasureAsync()
    {
        try
        {
            // 5 MB from Cloudflare's public speed test endpoint: a plain download, nothing sent.
            var sw = Stopwatch.StartNew();
            var bytes = await Http.GetByteArrayAsync("https://speed.cloudflare.com/__down?bytes=5000000");
            var mbit = bytes.Length * 8 / 1e6 / sw.Elapsed.TotalSeconds;
            _speed = $"{mbit:0.0} Mbit/s";
        }
        catch (Exception ex) when (Expected.Network(ex)) { _speed = "indisponible"; }
        RenderFacts();
    }

    async Task RunAsync()
    {
        if (_running) return;
        _running = true;
        _results.Clear();
        OkCount.Text = KoCount.Text = "…";
        Rows.Children.Clear();
        using var gate = new SemaphoreSlim(6);
        var tasks = _channels.Select(async c =>
        {
            await gate.WaitAsync();
            try { return await CheckAsync(c); } finally { gate.Release(); }
        }).ToList();
        foreach (var t in tasks)
        {
            var r = await t;
            _results.Add(r);
            Rows.Children.Add(Row(r));
            OkCount.Text = _results.Count(x => x.Ok).ToString();
            KoCount.Text = _results.Count(x => !x.Ok).ToString();
        }
        TextScale.Apply(Stage);
        _running = false;
    }

    static async Task<Result> CheckAsync(Channel c)
    {
        if (c.Type == "page") return new(c, true, "Page", "page officielle · " + new Uri(c.Url).Host);
        try
        {
            var s = await Resolver.ResolveAsync(c);
            var host = new Uri(s.Url).Host;
            // Dailymotion's CDN answers 403 to a bare request although the player gets the picture: when its
            // official API hands out a stream, count it as OK (a plain GET would only report false failures).
            if (c.Type == "dailymotion") return new(c, true, "OK", $"{s.Kind} · dailymotion (API)");
            using var req = new HttpRequestMessage(HttpMethod.Get, s.Url);
            if (c.UserAgent is not null) { req.Headers.UserAgent.Clear(); req.Headers.TryAddWithoutValidation("User-Agent", c.UserAgent); }
            using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
            if (!resp.IsSuccessStatusCode) return new(c, false, "Échec", $"HTTP {(int)resp.StatusCode} · {host}");
            return new(c, true, "OK", $"{s.Kind} · {host}");
        }
        catch (Exception ex)
        {
            var why = ex is ResolveException ? ex.Message : ex is TaskCanceledException ? "délai dépassé" : ex.Message;
            return new(c, false, "Échec", why.Length > 60 ? why[..60] : why);
        }
    }

    static Border Row(Result r)
    {
        var g = new Grid { Height = 46 };
        foreach (var w in new[] { 64.0, double.NaN, 130, 300 })
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = double.IsNaN(w) ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
        void Put(UIElement e, int col) { Grid.SetColumn(e, col); g.Children.Add(e); }
        Put(new TextBlock { Text = r.Channel.Badge, FontFamily = Display, FontWeight = FontWeights.Bold, FontSize = 20, Foreground = Res("Accent"), VerticalAlignment = VerticalAlignment.Center }, 0);
        Put(new TextBlock { Text = r.Channel.Name, FontSize = 19, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }, 1);
        var color = r.Ok ? Green : Res("Accent");
        var state = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        state.Children.Add(new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = color, Margin = new Thickness(0, 0, 8, 0) });
        state.Children.Add(new TextBlock { Text = r.State, FontSize = 16, FontWeight = FontWeights.Bold, Foreground = color });
        Put(state, 2);
        Put(new TextBlock { Text = r.Source, FontFamily = new FontFamily("Consolas"), FontSize = 14, Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xC9, 0xCF)), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }, 3);
        return new Border { Child = g, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Color.FromRgb(0x13, 0x15, 0x1A)), Padding = new Thickness(16, 0, 16, 0), Margin = new Thickness(0, 0, 0, 6) };
    }

    /// <summary>The local journal: one line per day (cuts, plays, problems), then today's events, newest first.</summary>
    void ShowJournal()
    {
        Rows.Children.Clear();
        Rows.Children.Add(Text("Les 30 derniers jours", 20, true));
        foreach (var (day, cuts, plays, crashes) in Journal.Summary().Where(d => d.Plays + d.Cuts + d.Crashes > 0))
        {
            var line = $"{day:dddd d MMMM} · {plays} chaîne(s) regardée(s) · {cuts} coupure(s)" + (crashes > 0 ? $" · {crashes} problème(s)" : "");
            Rows.Children.Add(new Border
            {
                Child = Text(line, 16, false, cuts + crashes > 0 ? Res("Accent") : Soft),
                Padding = new Thickness(16, 10, 16, 10),
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(Color.FromRgb(0x13, 0x15, 0x1A)),
                Margin = new Thickness(0, 0, 0, 6)
            });
        }
        var today = Journal.Read(DateTime.Today);
        var title = Text("Aujourd'hui", 20, true); title.Margin = new Thickness(0, 18, 0, 8);
        Rows.Children.Add(title);
        if (today.Count == 0) Rows.Children.Add(Text("Rien d'enregistré aujourd'hui.", 16, false, Muted));
        foreach (var e in Enumerable.Reverse(today).Take(60))
            Rows.Children.Add(new TextBlock
            {
                Text = $"{e.At:HH:mm:ss}  {e.Kind,-11} {e.Channel ?? ""}  {e.Text}",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 14,
                Foreground = e.Kind is "stall" or "reconnect" or "unavailable" or "crash" ? Res("Accent") : new SolidColorBrush(Color.FromRgb(0xC9, 0xC9, 0xCF)),
                Margin = new Thickness(16, 2, 0, 2),
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
        TextScale.Apply(Stage);
    }

    void CopyReport()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Telly {typeof(DiagnosticWindow).Assembly.GetName().Version?.ToString(3)} · Windows {Environment.OSVersion.Version} · {DateTime.Now:g}");
        sb.AppendLine($"Débit : {_speed} · coupures aujourd'hui : {_cuts}");
        sb.AppendLine($"{_results.Count(r => r.Ok)} OK, {_results.Count(r => !r.Ok)} à surveiller");
        foreach (var r in _results.OrderBy(r => r.Channel.Number)) sb.AppendLine($"{r.Channel.Number,4}  {r.Channel.Name,-30} {r.State,-6} {r.Source}");
        sb.AppendLine().AppendLine("Journal (7 derniers jours) :");
        foreach (var (day, cuts, plays, crashes) in Journal.Summary(7)) sb.AppendLine($"  {day:yyyy-MM-dd}  {plays} lectures, {cuts} coupures, {crashes} problèmes");
        foreach (var e in Journal.Read(DateTime.Today).Where(e => e.Kind is not "play").TakeLast(40)) sb.AppendLine($"  {e.At:HH:mm:ss} {e.Kind} {e.Channel} {e.Text}");
        try { Clipboard.SetText(sb.ToString()); MessageBox.Show(this, "Rapport copié. Collez-le dans un message à votre proche.", "Telly"); }
        catch (System.Runtime.InteropServices.ExternalException) { } // the clipboard is busy: the button can be pressed again
    }
}
