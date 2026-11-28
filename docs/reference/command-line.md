# Command line

A viewer never needs these. They are for development, tests, demos and support. Telly parses them once, at start-up
([`LaunchOptions`](../../src/Telly.Core/LaunchOptions.cs)); an unknown or malformed option is ignored.

## Arguments

| Argument | Effect |
|---|---|
| a `.m3u` / `.m3u8` file or an `http(s)` link | Adds that list (« Ouvrir avec Telly » on a playlist file) |
| `--setup` | Shows the five-step welcome again |
| `--no-setup` | Never shows the welcome (first launch included) |
| `--home` | Opens on the Accueil instead of full screen |
| `--channel <number>` | Starts on that channel instead of the last one watched |
| `--window <width>x<height>` | Opens as a plain window at the top left instead of full screen (demo recording) |
| `--topmost` | Keeps Telly above every other window |
| `--keys "<keys>"` | Replays keys inside Telly, three seconds after it opens, 0.7 s apart. Names are WPF key names (`Down`, `Enter`, `Escape`, `F1`, `D1`…), single digits are allowed, and `wait1500` waits 1.5 s. The first key leaves the start-up screen. |
| `--open settings[:section]` | Opens the Réglages, optionally on a section |
| `--open channels` / `--open diagnostic` | Opens « Gérer mes chaînes » / the Diagnostic |
| `--open reconnect` / `--open offline` | Shows the reconnection / no-network screen |
| `--open uninstall` / `--open uninstall2` | Shows the first / second uninstall question |
| `--open problem` | Shows the « Telly a eu un souci » screen |
| `--engine vlc` / `--engine mpv` | The playback engine: LibVLC (default) or libmpv, on trial ([ADR 0011](../adr/0011-playback-engine.md)) |
| `--uninstall keep` / `--uninstall erase` | Runs Telly's own « Désinstaller Telly » (installed copies only; used by the installer test) |

Example, the demo of the README:

```powershell
Telly.exe --no-setup --topmost --home --channel 2 --window 1600x900 --keys "wait8000 Right wait5000 Enter"
```

## Environment variables

| Variable | Effect |
|---|---|
| `TELLY_DATA_DIR` | Telly's data folder instead of `%APPDATA%\Telly` |
| `TELLY_IDLE_SECONDS` | Seconds without a key before « Vous regardez toujours ? » (default 4 hours) |
| `TELLY_DEBUG` | A file where Telly appends start-up traces |
| `TELLY_LIBMPV` | With `--engine mpv`: the path of the LGPL `libmpv-2.dll` (else next to `Telly.exe`) |
| `TELLY_VLC_LOG` | A file where LibVLC writes its warnings and errors |
| `CHANNELS_SIGNING_KEY` | For `build/sign-channels.cs` and `build/check-channels.ps1`: the private key (PEM) |

## Build scripts

| Script | Does |
|---|---|
| `build/check-channels.ps1` | Tests every stream, writes `channels/report.md`, copies and signs the list |
| `build/check-playback.ps1` | Plays channels in the app and reports picture size, time to the first picture, cuts, backup or fallback |
| `build/resolve-channels.cs` | Prints the addresses Telly would play now (`dotnet run build/resolve-channels.cs -- 2 13`) |
| `build/bench-players.ps1` | Compares VLC 3, VLC 4 and mpv on Telly's channels ([ADR 0011](../adr/0011-playback-engine.md)) |
| `build/sign-channels.cs` | Signs a list with Ed25519; `--new-key`, `--public-key` (run with `dotnet run`) |
| `build/coverage.ps1` | Tests and the 80 % coverage gate of `Telly.Core` |
| `build/pack.ps1 -Version x.y.z` | Packs a Velopack release into `releases/` |
| `build/installer-test.ps1` | Installs, uninstalls, reinstalls, uninstalls, checks nothing is left |
| `build/make-icon.ps1` | Rebuilds `Telly.ico` and the 512 px icon |
| `assets/demo/record.ps1` | Records the README's GIF ([how](../how-to/record-the-demo.md)) |
| `assets/demo/screenshots.ps1` | Takes the screenshots of the README and the docs |
