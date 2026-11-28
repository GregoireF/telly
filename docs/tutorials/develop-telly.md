# Develop Telly

In this tutorial you build Telly from source, run it, run the tests, then make a small change and watch it in the
app. It takes about twenty minutes.

## Before you start

- Windows 10 or 11, 64-bit.
- The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). [`global.json`](../../global.json) pins the
  feature band.
- Git, and optionally PowerShell 7 (`pwsh`) for the scripts in [`build/`](../../build).

## 1. Build and run

```powershell
git clone https://github.com/GregoireF/telly
cd telly
dotnet run --project src/Telly.App
```

The first launch opens the five-step welcome. To skip it while you work, start the built app directly:

```powershell
src\Telly.App\bin\Debug\net10.0-windows\win-x64\Telly.exe --no-setup
```

A Debug build is never "installed": it does not look for updates, and it keeps its data where an installed copy
would (`%APPDATA%\Telly`, see [Files and folders](../reference/files-and-folders.md)).

## 2. Find your way around

```text
src/Telly.Core   the logic, without any window: channels, resolvers, guide, quality, playback health, navigation
src/Telly.App    the WPF app: windows, overlay, LibVLC playback, WebView2, Quick Assist bridge, updates
tests/           xUnit tests of Telly.Core and of the data (no network: requests are faked)
build/           scripts: nightly check and signing, packing, installer test, coverage, icon
.github/         workflows (CI, nightly channels, release, security)
```

The split matters: `Telly.Core` is kept free of WPF so it can be tested fully. The CI fails if its line coverage
drops under 80 %.

## 3. Run the tests

```powershell
dotnet test
pwsh build/coverage.ps1     # the same gate as the CI: tests + 80 % of Telly.Core's lines
dotnet format --verify-no-changes
```

All three must pass before a pull request is merged ([workflows](../reference/workflows.md)).

## 4. Change something and see it

Let's make the zapping card stay four seconds instead of three.

1. Open [`src/Telly.App/OverlayWindow.xaml.cs`](../../src/Telly.App/OverlayWindow.xaml.cs) and find `_chipTimer`.
2. Change `TimeSpan.FromSeconds(3)` to `TimeSpan.FromSeconds(4)`.
3. Run Telly with its key-replay hook, so you do not have to press anything:

   ```powershell
   dotnet build src/Telly.App
   src\Telly.App\bin\Debug\net10.0-windows\win-x64\Telly.exe --no-setup --channel 2 --window 1280x720 --keys "wait3000 Right"
   ```

   Telly opens on France 2 in a window, waits three seconds, then zaps: the card stays a second longer.
4. Put the value back; the design was validated at three seconds.

`--keys`, `--channel` and `--window` are described in [Command line](../reference/command-line.md).

## What you did

- Built and ran Telly, and skipped its welcome.
- Ran the tests, the coverage gate and the format check.
- Changed a timing and checked it in the app with the test hooks.

Next: [Add or fix a channel](../how-to/add-or-fix-a-channel.md), or read the [architecture](../explanation/architecture.md).
