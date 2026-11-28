using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Xml;

namespace Telly;

/// <summary>
/// The failures Telly expects and gets past without a word: a busy or read-only disk, no network, a damaged file.
/// Catching these, and only these, keeps the TV going without hiding a programming error.
/// </summary>
internal static class Expected
{
    /// <summary>A file that cannot be read, written or deleted.</summary>
    public static bool Disk(Exception ex) => ex is IOException or UnauthorizedAccessException;

    /// <summary>No network, a server that refuses or times out.</summary>
    public static bool Network(Exception ex) => ex is HttpRequestException or TaskCanceledException or IOException;

    /// <summary>Content that is not what it should be: damaged JSON, XML, zip, or a missing field.</summary>
    public static bool Data(Exception ex) =>
        ex is JsonException or XmlException or InvalidDataException or FormatException or KeyNotFoundException or InvalidOperationException;

    /// <summary>Any of the above: for work that reads from the network and writes to disk.</summary>
    public static bool Any(Exception ex) => Disk(ex) || Network(ex) || Data(ex);
}
