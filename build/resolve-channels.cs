#:project ../src/Telly.Core/Telly.Core.csproj
#:property TargetFramework=net10.0-windows
#:property PublishAot=false
#:property JsonSerializerIsReflectionEnabledByDefault=true
// Prints "number<TAB>kind<TAB>address" for the channel numbers given, resolved with Telly's own resolver: what Telly
// would play right now (fresh tokens). The addresses expire within minutes; resolve them just before use.
//
// Usage:
//   dotnet run build/resolve-channels.cs -- 2 13 15
using Telly;

var list = System.Text.Json.JsonSerializer.Deserialize<Root>(
    File.ReadAllText(Path.Combine(AppContext.GetData("EntryPointFileDirectoryPath") as string ?? ".", "..", "src", "Telly.App", "channels.json")),
    new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!.Channels;
foreach (var n in args.Select(int.Parse))
{
    var c = list.First(x => x.Number == n);
    try
    {
        var s = await Resolver.ResolveAsync(c);
        Console.WriteLine($"{n}\t{s.Kind}\t{s.Url}");
    }
    catch (Exception ex) when (ex is ResolveException or HttpRequestException or TaskCanceledException)
    {
        Console.WriteLine($"{n}\terror\t{ex.Message.Split('\n')[0]}");
    }
}

sealed class Root { public List<Channel> Channels { get; set; } = []; }
