using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace Telly;

/// <summary>The viewer's choices, from the welcome and the Réglages, saved in prefs.json.</summary>
public sealed class Prefs
{
    public bool SetupDone { get; set; }

    /// <summary>The weather's town. Paris until the welcome asks for the real one.</summary>
    public string City { get; set; } = "Paris";
    public double Latitude { get; set; } = 48.8566;
    public double Longitude { get; set; } = 2.3522;

    /// <summary>« La télé démarre toute seule »: Telly opens with Windows.</summary>
    public bool AutoStart { get; set; } = true;

    /// <summary>Accueil background: <c>direct</c> (the blurred live picture), <c>collines</c>, <c>montagnes</c> or <c>foret</c>.</summary>
    public string Background { get; set; } = "direct";

    /// <summary>The accent colour: amber by default, or blue, green, pink.</summary>
    public string Accent { get; set; } = "#FFB020";

    /// <summary>Text size: 1 normal, 1.15 large, 1.3 very large.</summary>
    public double TextScale { get; set; } = 1.0;

    public int StartVolume { get; set; } = 80;

    /// <summary>« Qualité de l'image »: <c>auto</c>, <c>moyenne</c> or <c>eco</c> (<see cref="Telly.Quality"/>).</summary>
    public string Quality { get; set; } = "auto";

    public bool ShowWeather { get; set; } = true;

    /// <summary>What the previous start saw, for the « Telly a été mis à jour » and « Liste mise à jour » toasts.</summary>
    public string? LastVersion { get; set; }
    public string? ChannelsHash { get; set; }

    /// <summary>« Mes chaînes »: hidden channel ids, and a custom order per category.</summary>
    public List<string> Hidden { get; set; } = [];
    public Dictionary<string, List<string>> Order { get; set; } = [];

    static string FilePath => Path.Combine(Settings.Dir, "prefs.json");
    static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
    static Prefs? _current;

    public static Prefs Current => _current ??= Load();

    /// <summary>Forgets the loaded choices: the next read comes from the file again.</summary>
    internal static void Reload() => _current = null;

    public void Save()
    {
        try { Directory.CreateDirectory(Settings.Dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Indented)); }
        catch (Exception ex) when (Expected.Disk(ex)) { } // kept in memory for this session
    }

    static Prefs Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<Prefs>(File.ReadAllText(FilePath)) ?? new() : new(); }
        catch (Exception ex) when (Expected.Disk(ex) || Expected.Data(ex)) { return new(); }
    }

    // ---------- Opening with Windows: the per-user Run key, no admin rights needed ----------

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>The value's name in the Run key. Tests use their own, never Telly's.</summary>
    internal static string RunValueName { get; set; } = "Telly";

    public static bool AutoStartRegistered
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(RunValueName) is not null;
            }
            catch (System.Security.SecurityException) { return false; }
        }
    }

    public static void ApplyAutoStart(bool on)
    {
        try
        {
            if (on)
            {
                // A fresh profile may not have the Run key yet.
                using var created = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
                created.SetValue(RunValueName, $"\"{Environment.ProcessPath}\"");
                return;
            }
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            key?.DeleteValue(RunValueName, throwOnMissingValue: false);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException) { } // a locked-down account
    }
}
