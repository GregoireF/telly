using System.IO;
using System.Net.Http;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Telly;

/// <summary>Channel logos: downloaded once, kept in %LOCALAPPDATA%\Telly\logos, then read from disk (works offline).</summary>
public static class LogoCache
{
    /// <param name="Light">Mostly white/light artwork on a transparent background: unreadable on a white plate.</param>
    public sealed record Logo(BitmapSource Image, Color Tint, bool Light);

    static readonly HttpClient Http = Net.Client(TimeSpan.FromSeconds(15));
    static readonly Dictionary<string, Task<Logo?>> Tasks = [];
    static string Dir => Path.Combine(Settings.Dir, "logos");

    // Logo hosts (imgur above all) rate-limit bursts: a few downloads at a time, and a failure is retried later.
    static readonly SemaphoreSlim Gate = new(4);

    public static Task<Logo?> GetAsync(string? url)
    {
        if (string.IsNullOrEmpty(url)) return Task.FromResult<Logo?>(null);
        lock (Tasks)
        {
            if (!Tasks.TryGetValue(url, out var t)) Tasks[url] = t = LoadAsync(url);
            return t;
        }
    }

    static async Task<Logo?> LoadAsync(string url)
    {
        try
        {
            var path = Path.Combine(Dir, UserLists.Hash(url) + ".img");
            byte[] bytes;
            if (File.Exists(path)) bytes = await File.ReadAllBytesAsync(path);
            else
            {
                await Gate.WaitAsync();
                try
                {
                    for (int attempt = 0; ; attempt++)
                    {
                        try { bytes = await Http.GetByteArrayAsync(url); break; }
                        catch when (attempt < 2) { await Task.Delay(1500 * (attempt + 1)); }
                    }
                }
                finally { Gate.Release(); }
                Directory.CreateDirectory(Dir);
                await File.WriteAllBytesAsync(path, bytes);
            }
            return await Task.Run(() =>
            {
                var img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.DecodePixelWidth = 400;
                img.StreamSource = new MemoryStream(bytes);
                img.EndInit();
                img.Freeze();
                return new Logo(img, Tint(img), IsLight(img));
            });
        }
        catch
        {
            // Forget the failure so the next screen that shows this channel tries again.
            lock (Tasks) Tasks.Remove(url);
            return null;
        }
    }

    /// <summary>True when most visible pixels are near-white and the background is transparent.</summary>
    static bool IsLight(BitmapSource src)
    {
        var bmp = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = bmp.PixelWidth, h = bmp.PixelHeight, stride = w * 4;
        var px = new byte[stride * h];
        bmp.CopyPixels(px, stride, 0);
        int visible = 0, light = 0, clear = 0;
        for (int i = 0; i < px.Length; i += 16)
        {
            byte B = px[i], G = px[i + 1], R = px[i + 2], A = px[i + 3];
            if (A < 40) { clear++; continue; }
            visible++;
            if (0.299 * R + 0.587 * G + 0.114 * B > 215) light++;
        }
        // 40 %: catches two-tone logos that are mostly white (Scream'IN: white word + red "IN").
        return clear > visible / 4 && visible > 0 && light > visible * 0.4;
    }

    /// <summary>The logo's dominant saturated colour, used for the ambient light behind the hero (design: hero.tint).</summary>
    static Color Tint(BitmapSource src)
    {
        var bmp = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = bmp.PixelWidth, h = bmp.PixelHeight, stride = w * 4;
        var px = new byte[stride * h];
        bmp.CopyPixels(px, stride, 0);
        double r = 0, g = 0, b = 0, wsum = 0;
        for (int i = 0; i < px.Length; i += 16)
        {
            byte B = px[i], G = px[i + 1], R = px[i + 2], A = px[i + 3];
            if (A < 128) continue;
            int max = Math.Max(R, Math.Max(G, B)), min = Math.Min(R, Math.Min(G, B));
            double sat = max == 0 ? 0 : (max - min) / (double)max;
            if (sat < 0.35 || max < 60) continue;           // skip white, grey, black
            r += R * sat; g += G * sat; b += B * sat; wsum += sat;
        }
        return wsum < 1 ? Color.FromRgb(0x3F, 0x3F, 0x46) : Color.FromRgb((byte)(r / wsum), (byte)(g / wsum), (byte)(b / wsum));
    }
}
