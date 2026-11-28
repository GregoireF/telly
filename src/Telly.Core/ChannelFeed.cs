using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using NSec.Cryptography;

namespace Telly;

/// <summary>
/// The signed daily channel list (docs/explanation/signed-channel-list.md). Telly downloads channels.json and its
/// .sig from the `channels` branch and keeps the list only if the Ed25519 signature matches the key built into Telly,
/// the JSON is well-formed, it has at least 20 channels, and no stream is plain http (outside <see cref="HttpOnly"/>).
/// The verified copy goes to the data folder and is used from the next start; until then, the last good one.
/// </summary>
public static class ChannelFeed
{
    static readonly HttpClient Http = Net.Client(TimeSpan.FromSeconds(30));

    public static string CachePath => Path.Combine(Settings.Dir, "channels.json");

    /// <param name="url">Where the list is published; by default the repository set in Config.</param>
    public static async Task RefreshAsync(string? url = null)
    {
        url ??= Config.ChannelsUrl;
        if (url is null) return;
        try
        {
            var json = await Http.GetByteArrayAsync(url);
            var sig = Convert.FromBase64String((await Http.GetStringAsync(url + ".sig")).Trim());
            if (!Verify(json, sig)) { Journal.Write("update", "liste des chaînes refusée : signature invalide"); return; }
            if (!Sane(json, out var why)) { Journal.Write("update", "liste des chaînes refusée : " + why); return; }
            Directory.CreateDirectory(Settings.Dir);
            var old = File.Exists(CachePath) ? await File.ReadAllBytesAsync(CachePath) : null;
            if (old is not null && old.AsSpan().SequenceEqual(json)) return;
            await File.WriteAllBytesAsync(CachePath, json);
            Journal.Write("update", "nouvelle liste des chaînes vérifiée, utilisée au prochain démarrage");
        }
        catch (Exception ex) when (Expected.Any(ex)) { } // offline, or not published yet: keep the last good list
    }

    /// <summary>True when <paramref name="signature"/> (Ed25519, 64 bytes) was made on these exact bytes with Telly's key.</summary>
    public static bool Verify(byte[] data, byte[] signature) => Verify(data, signature, PublicKeyPem);

    /// <summary>Telly's public key; tests use a throwaway key pair instead.</summary>
    internal static string PublicKeyPem { get; set; } = Config.ChannelsPublicKey;

    internal static bool Verify(byte[] data, byte[] signature, string publicKeyPem)
    {
        try
        {
            var ed25519 = SignatureAlgorithm.Ed25519;
            var key = PublicKey.Import(ed25519, Encoding.ASCII.GetBytes(publicKeyPem.Trim()), KeyBlobFormat.PkixPublicKeyText);
            return ed25519.Verify(key, data, signature);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or InvalidOperationException) { return false; }
    }
    /// <summary>
    /// Channels kept on purpose although their host has no https at all (checked by the tests). Any other plain http
    /// address makes the whole downloaded list refused.
    /// </summary>
    public static readonly IReadOnlySet<string> HttpOnly = new HashSet<string> { "streambox-31" };

    internal static bool Sane(byte[] json, out string why)
    {
        why = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            var list = doc.RootElement.GetProperty("channels");
            if (list.GetArrayLength() < 20) { why = "trop peu de chaînes"; return false; }
            foreach (var c in list.EnumerateArray())
            {
                var type = c.GetProperty("type").GetString();
                var u = c.GetProperty("url").GetString() ?? "";
                if (c.TryGetProperty("id", out var id) && HttpOnly.Contains(id.GetString() ?? "")) continue;
                if (type is "hls" or "audio" or "page" && !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) { why = "adresse non sécurisée : " + u; return false; }
            }
            return true;
        }
        catch (Exception ex) { why = ex.Message; return false; }
    }
}
