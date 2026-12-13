# Third-party notices

Telly is licensed under Apache-2.0 ([LICENSE](LICENSE)). It ships, unmodified, the components below, each under its own licence.
The two playback engines are LGPL libraries shipped as separate DLLs next to `Telly.exe`: you may replace them with
your own build of the same version.

## Playback

| Component | Licence | Source |
|---|---|---|
| LibVLC 3.0.24 (VideoLAN.LibVLC.Windows) | LGPL-2.1-or-later | <https://code.videolan.org/videolan/vlc/-/tree/3.0.x> |
| LibVLCSharp, LibVLCSharp.WPF 3.10 | LGPL-2.1-or-later | <https://code.videolan.org/videolan/LibVLCSharp> |
| libmpv (`libmpv-2.dll`, mpv commit `1eab28e7b5`), LGPL build | LGPL-2.1-or-later | mpv: <https://github.com/mpv-player/mpv/tree/1eab28e7b5> · build: <https://github.com/zhongfly/mpv-winbuild/releases/tag/2026-11-27-1eab28e7b5> |
| FFmpeg, linked statically into that `libmpv-2.dll` | LGPL-3.0-or-later | <https://ffmpeg.org/download.html>; exact sources and build recipe: the libmpv build above |

`build/get-libmpv.ps1` names the exact libmpv release and its SHA-256. Its build excludes every GPL-only option, so
Telly can ship it; a GPL build of libmpv must never be shipped with Telly.

## Application

| Component | Licence | Source |
|---|---|---|
| Velopack (installer and updates) | MIT | <https://github.com/velopack/velopack> |
| NSec.Cryptography | MIT | <https://github.com/ektrah/nsec> |
| libsodium (inside NSec) | ISC | <https://github.com/jedisct1/libsodium> |
| Microsoft.Web.WebView2 | Microsoft WebView2 SDK licence | <https://www.nuget.org/packages/Microsoft.Web.WebView2> |
| .NET runtime (self-contained) | MIT | <https://github.com/dotnet/runtime> |

## Fonts and pictures

| Asset | Licence |
|---|---|
| Atkinson Hyperlegible (Braille Institute) | SIL Open Font License 1.1 (`Fonts/OFL-AtkinsonHyperlegible.txt`) |
| Space Grotesk (Florian Karsten) | SIL Open Font License 1.1 (`Fonts/OFL-SpaceGrotesk.txt`) |
| Backgrounds `collines.jpg` (Andrew Ridley), `foret.jpg` (Christian Joudrey), `montagnes.jpg` | Unsplash License |

## Data used at run time

The TV guide comes from [xmltvfr.fr](https://xmltvfr.fr), the weather from [Open-Meteo](https://open-meteo.com)
(CC BY 4.0). Channel names and logos belong to their owners.
