using System.IO;
using System.Text.RegularExpressions;

namespace Telly;

/// <summary>The five pills of the top bar. Sport and regional news go to Info, music to Films &amp; séries.</summary>
public static class Categories
{
    public const string Fav = "Favoris";
    public const string Tnt = "Chaînes TNT";
    public static readonly string[] All = [Fav, "Info", Tnt, "Films & séries", "Radio"];

    /// <summary>The category of an imported channel, from its playlist group (iptv-org style, English or French).</summary>
    public static string FromGroup(string? group, string name, bool audio)
    {
        if (audio) return "Radio";
        var g = (group ?? "").ToLowerInvariant();
        if (Has(g, "radio")) return "Radio";
        if (Has(g, "news", "info", "actualit", "business", "weather", "météo", "sport", "local", "region", "région")) return "Info";
        if (Has(g, "movie", "film", "cinéma", "cinema", "series", "série", "serie", "comedy", "comédie", "music", "musique",
                "documentary", "documentaire", "cooking", "travel", "outdoor", "auto", "lifestyle", "entertainment")) return "Films & séries";
        return Tnt;
    }

    static bool Has(string s, params string[] keys) => keys.Any(s.Contains);
}

/// <summary>
/// What Telly hides from imported lists (and never ships in its own): children's and teen channels, reality TV,
/// shopping, religious and adult channels, overseas and foreign channels, and regional channels outside Paris and
/// Hauts-de-France. Applied when a list is shown; the saved copy of the list stays whole.
/// </summary>
public static partial class ImportFilter
{
    [GeneratedRegex(@"gulli|tiji|canal ?j\b|disney|nick|cartoon|boomerang|piwi|toonami|mangas|baby|kids|junior|toons|enfant|teen|ado\b|anime|dessin|manga|game ?one|j-one|one piece|conan|inazuma|pokemon|caillou|mr bean|gong", RegexOptions.IgnoreCase)]
    private static partial Regex Kids();

    [GeneratedRegex(@"t[ée]l[ée]-?r[ée]alit|dating|h[ée]l[èe]ne et les|ann[ée]es fac|filles d'?[àa] c[ôo]t[ée]|d[ée]teste chris|v[ée]rit[ée] qui compte|miracle de l'amour|shopping|achat|t[ée]l[ée]shopping|gospel|evang|cath|kto|islam|coran|church|eglise|église|torah|fashion|hot\b|adult|xxx", RegexOptions.IgnoreCase)]
    private static partial Regex Unwanted();

    [GeneratedRegex(@"r[ée]union|martinique|guadeloupe|guyane|mayotte|polyn[ée]sie|cal[ée]donie|tahiti|wallis|saint-pierre|1[èe]re\b|antilles|ayiti|haïti|haiti|africa|afrique|cameroun|congo|s[ée]n[ée]gal|ivoire|maroc|alg[ée]r|tunis|mboa|kitoko|naija|jama|mziki|muzika|afrikora|vanilla|caribbean|lyon|marseille|alsace|azur|nice|var\b|provence|alpes|normandie|bretagne|tébéo|tebeo|vosges|colmar|mulhouse|lorraine|corse|occitanie|toulouse|bordeaux|nantes|cannes|monaco|brionnais|savoie|auvergne|bourgogne|limousin|périgord|perigord|landes|pyr[ée]n[ée]es|montpellier|s[èe]te|littoral fm|zenith|via ?t[ée]l[ée]|viamatele|tv3v|tv7|ilTV|carac|mdl\b|puissance|generations", RegexOptions.IgnoreCase)]
    private static partial Regex Elsewhere();

    public static bool Keep(string name, string? group, string? tvgId)
    {
        var g = group ?? "";
        if (g.Contains("Kids", StringComparison.OrdinalIgnoreCase) || g.Contains("Animation", StringComparison.OrdinalIgnoreCase)
            || g.Contains("Family", StringComparison.OrdinalIgnoreCase) || g.Contains("Religious", StringComparison.OrdinalIgnoreCase)
            || g.Contains("Shop", StringComparison.OrdinalIgnoreCase)) return false;
        // iptv-org ids end with the country ("TF1.fr", "Reunion1ere.re"): metropolitan France only.
        if (tvgId is { Length: > 0 } && tvgId.Split('@')[0].Split('.').LastOrDefault()?.ToLowerInvariant() is { } country && country != "fr")
            return false;
        return !Kids().IsMatch(name) && !Unwanted().IsMatch(name) && !Elsewhere().IsMatch(name);
    }
}

/// <summary>The viewer's favourite channels (favorites.txt). Before any choice: BFMTV, CNews, L'Équipe.</summary>
public static class Favorites
{
    static string FilePath => Path.Combine(Settings.Dir, "favorites.txt");
    static readonly string[] Defaults = ["bfmtv", "cnews", "lequipe"];
    static List<string>? _ids;

    public static List<string> Ids
    {
        get
        {
            if (_ids is not null) return _ids;
            try { _ids = File.Exists(FilePath) ? [.. File.ReadAllLines(FilePath).Where(l => l.Length > 0)] : [.. Defaults]; }
            catch (Exception ex) when (Expected.Disk(ex)) { _ids = [.. Defaults]; }
            return _ids;
        }
    }

    public static bool Contains(Channel c) => Ids.Contains(c.Id);

    /// <summary>Replaces the favourites (the welcome's choice).</summary>
    public static void Set(IEnumerable<string> ids)
    {
        var chosen = ids.ToList();
        Ids.Clear();
        Ids.AddRange(chosen);
        Save();
    }

    public static void Toggle(Channel c)
    {
        if (!Ids.Remove(c.Id)) Ids.Add(c.Id);
        Save();
    }

    static void Save()
    {
        try { Directory.CreateDirectory(Settings.Dir); File.WriteAllLines(FilePath, Ids); }
        catch (Exception ex) when (Expected.Disk(ex)) { } // kept in memory for this session
    }
}
