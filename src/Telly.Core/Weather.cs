using System.Net.Http;
using System.Text.Json;

namespace Telly;

/// <summary>
/// The weather in the corner of the Accueil, from Open-Meteo (free, no account, no key). Only the town the viewer
/// typed, then its coordinates, are sent.
/// </summary>
public static class Weather
{
    public sealed record Now(double Temperature, int Code);

    public static string Place => Prefs.Current.City;
    static readonly HttpClient Http = Net.Client(TimeSpan.FromSeconds(10));

    public sealed record City(string Name, string Region, double Latitude, double Longitude);

    /// <summary>Towns matching what is typed (Open-Meteo geocoding, France only).</summary>
    public static async Task<List<City>> SearchAsync(string text)
    {
        try
        {
            var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(text)}&count=5&language=fr&countryCode=FR";
            using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
            if (!doc.RootElement.TryGetProperty("results", out var res)) return [];
            return res.EnumerateArray().Select(r => new City(
                r.GetProperty("name").GetString() ?? "",
                (r.TryGetProperty("admin2", out var a2) ? a2.GetString() : r.TryGetProperty("admin1", out var a1) ? a1.GetString() : "") ?? "",
                r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble())).ToList();
        }
        catch (Exception ex) when (Expected.Network(ex) || Expected.Data(ex)) { return []; }
    }

    public static async Task<Now?> GetAsync()
    {
        try
        {
            var p = Prefs.Current;
            var url = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={p.Latitude}&longitude={p.Longitude}&current=temperature_2m,weather_code&timezone=Europe%2FParis");
            using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
            var cur = doc.RootElement.GetProperty("current");
            return new Now(cur.GetProperty("temperature_2m").GetDouble(), cur.GetProperty("weather_code").GetInt32());
        }
        catch (Exception ex) when (Expected.Network(ex) || Expected.Data(ex)) { return null; }
    }

    /// <summary>Stroke icon (24×24 box) for a WMO weather code: sun, cloud, rain, snow, storm, fog.</summary>
    public static string Icon(int code) => code switch
    {
        0 or 1 => "M12,8 A4,4 0 1 1 11.99,8 Z M12 2v2M12 20v2M2 12h2M20 12h2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4",
        2 or 3 => "M7 18h10a4 4 0 0 0 .6-8A6 6 0 0 0 6.2 11 3.5 3.5 0 0 0 7 18z",
        45 or 48 => "M4 10h16M4 14h16M6 18h12M6 6h12",
        >= 51 and <= 67 or >= 80 and <= 82 => "M7 14h10a4 4 0 0 0 .6-8A6 6 0 0 0 6.2 7 3.5 3.5 0 0 0 7 14z M8 17l-1 3M12 17l-1 3M16 17l-1 3",
        >= 71 and <= 77 or 85 or 86 => "M7 14h10a4 4 0 0 0 .6-8A6 6 0 0 0 6.2 7 3.5 3.5 0 0 0 7 14z M8 18h.01M12 20h.01M16 18h.01",
        >= 95 => "M7 14h10a4 4 0 0 0 .6-8A6 6 0 0 0 6.2 7 3.5 3.5 0 0 0 7 14z M12 14l-2 4h4l-2 4",
        _ => "M7 18h10a4 4 0 0 0 .6-8A6 6 0 0 0 6.2 11 3.5 3.5 0 0 0 7 18z",
    };
}
