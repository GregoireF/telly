using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;

// Telly keeps static state (preferences, favourites, the fake network): tests run one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Telly.Tests;

/// <summary>
/// Runs before any test: Telly's data folder points to a fresh temp directory, never the user's real data,
/// and the network is "offline" unless a test plugs a <see cref="FakeNet"/> in.
/// </summary>
internal static class TestSetup
{
    public static readonly string DataDir = Path.Combine(Path.GetTempPath(), "telly-tests-" + Guid.NewGuid().ToString("N")[..8]);

    [ModuleInitializer]
    internal static void Init()
    {
        Directory.CreateDirectory(DataDir);
        Environment.SetEnvironmentVariable("TELLY_DATA_DIR", DataDir);
        Offline();
    }

    public static void Offline() => Net.Fake = (_, _) => throw new HttpRequestException("tests are offline");

    /// <summary>The repository's root folder (the one holding Telly.sln).</summary>
    public static string RepoRoot
    {
        get
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "Telly.sln"))) return d.FullName;
            throw new DirectoryNotFoundException("Telly.sln not found above " + AppContext.BaseDirectory);
        }
    }

    public static string DataFile(string name) => Path.Combine(AppContext.BaseDirectory, "Data", name);

    /// <summary>A fresh empty folder for one test.</summary>
    public static string TempDir()
    {
        var d = Path.Combine(DataDir, "tmp-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(d);
        return d;
    }

    public static Channel Tv(string id, int number, string? cat = null) =>
        new() { Id = id, Number = number, Name = id.ToUpperInvariant(), Category = cat ?? Categories.Tnt };
}
