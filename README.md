<div align="center">

<img src="src/Telly.App/Images/icon-512.png" alt="Telly's icon: an amber t on a dark rounded square" width="96">

# Telly

**Live French TV and radio on a Windows PC, for people who just want to press one button.**

[![CI](https://github.com/GregoireF/telly/actions/workflows/ci.yml/badge.svg)](https://github.com/GregoireF/telly/actions/workflows/ci.yml)
[![coverage](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2FGregoireF%2Ftelly%2Fbadges%2Fcoverage.json)](docs/tutorials/develop-telly.md#3-run-the-tests)
[![tests](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2FGregoireF%2Ftelly%2Fbadges%2Ftests.json)](https://github.com/GregoireF/telly/actions/workflows/ci.yml)
[![channels](https://github.com/GregoireF/telly/actions/workflows/channels.yml/badge.svg)](https://github.com/GregoireF/telly/blob/channels/report.md)
[![CodeQL](https://github.com/GregoireF/telly/actions/workflows/codeql.yml/badge.svg)](https://github.com/GregoireF/telly/actions/workflows/codeql.yml)
[![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/GregoireF/telly/badge)](https://scorecard.dev/viewer/?uri=github.com/GregoireF/telly)
<br>
[![Release](https://img.shields.io/github/v/release/GregoireF/telly?sort=semver)](https://github.com/GregoireF/telly/releases/latest)
[![SLSA Build Level 2](https://slsa.dev/images/gh-badge-level2.svg)](#install)
[![Downloads](https://img.shields.io/github/downloads/GregoireF/telly/total)](https://github.com/GregoireF/telly/releases)
[![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)](#install)
[![.NET 10](https://img.shields.io/badge/.NET-10%20LTS-512BD4)](https://dotnet.microsoft.com/)
[![Channel list: signed Ed25519](https://img.shields.io/badge/channel%20list-signed%20Ed25519-2ea44f)](docs/explanation/signed-channel-list.md)
[![No telemetry](https://img.shields.io/badge/telemetry-none-2ea44f)](docs/adr/0005-no-telemetry.md)
[![Commits: gitmoji + Conventional Commits](https://img.shields.io/badge/commits-gitmoji%20%2B%20conventional-FFDD67)](https://github.com/GregoireF/ship-it)
[![License: Apache-2.0](https://img.shields.io/badge/license-Apache--2.0-2ea44f)](LICENSE)

<img alt="Telly on a PC: the Accueil with its rows of channel tiles, a channel full screen with its small number card, the bottom strip, the channel guide, then the remote-help screen where a code is typed in 6 big boxes" src="assets/demo/demo.gif" width="760">

</div>

## Why Telly

Telly was built for an elderly relative who watches the news and sport live on a modest Windows PC, with no TV set.
On the channels' websites, every evening looked the same: cookie banners, ads, a player that freezes, a page to reload,
and a phone call when nothing worked. The same free streams, read by a real video player, are lighter, steadier and
need no clicks at all.

So Telly opens straight on the last channel, full screen, and keeps playing. Everything else (choosing a channel, the
guide, the radio, asking for help) is one key or one big tile away, in French, with large text.

## What it does

- **Opens on the TV.** The last channel starts full screen, at PC start-up if you want, with no window to manage.
- **About 90 free channels and radios**: the TNT channels that have a free official stream (France 2–5, Arte, BFMTV,
  CNews, LCI, franceinfo, L'Équipe…), free FAST channels, and the main French radios.
- **Zapping like a TV**: type a channel number, or ◀ ▶. A big Accueil with rows of tiles, a guide with what is on now
  and next, favorites, and a radio screen.
- **The best picture the source offers.** Telly asks for the top quality (up to 1080p), steps down by itself when the
  connection struggles, and climbs back after 10 quiet minutes. A channel with 2 sources switches to its backup.
- **It heals itself.** A frozen picture is restarted quietly; a dropped stream is retried with a countdown on screen;
  no connection means "Telly reprendra tout seul", never an error box.
- **Remote help in one step.** The help screen (F1) has 6 big boxes: type or paste the code your helper reads you on
  the phone, and Telly opens Windows Quick Assist and enters the code for you.
- **A channel list that fixes itself.** Every night a GitHub Action tests every stream, signs the list (Ed25519) and
  publishes it. Installed copies only accept a list signed with the key built into them.
- **Updates on its own**, silently, when Telly closes. Nothing to install, no admin rights needed.
- **No account, no telemetry.** A local journal (30 days) helps whoever does the remote support; nothing leaves the PC.

<p align="center">
  <img src="assets/screenshots/home.png" alt="The Accueil: France 2 live in the preview window, what is on now and next, the Regarder and Guide buttons, and the row of TNT channel tiles" width="760">
  <br><sub><b>Accueil</b>: the channel playing in its preview, what is on now and next, one row of tiles per category.</sub>
</p>

<table>
  <tr>
    <td width="50%"><img src="assets/screenshots/watch.png" alt="BFMTV full screen with the strip at the bottom: the categories and the favorite channels' tiles"></td>
    <td width="50%"><img src="assets/screenshots/guide.png" alt="The channel guide: the TNT channels with their program on the left, France 2 live and its program on the right"></td>
  </tr>
  <tr>
    <td><sub><b>Full screen</b>, with the strip that ▲ ▼ opens: change channel without leaving the picture.</sub></td>
    <td><sub><b>Guide des chaînes</b> (<kbd>G</kbd>): what is on now and next, the live in the preview.</sub></td>
  </tr>
  <tr>
    <td width="50%"><img src="assets/screenshots/radio.png" alt="The radio screen: the list of stations on the left, FIP playing on the right with a level meter"></td>
    <td width="50%"><img src="assets/screenshots/help.png" alt="The remote-help screen: 3 steps, and a code being typed in 6 big boxes"></td>
  </tr>
  <tr>
    <td><sub><b>Radio</b>: the main French stations, filtered by Info, Musique, Culture.</sub></td>
    <td><sub><b>Aide à distance</b> (<kbd>F1</kbd>): the code typed here goes straight into Quick Assist.</sub></td>
  </tr>
</table>

## Install

1. Download **`Telly-win-Setup.exe`** from the [latest release](https://github.com/GregoireF/telly/releases/latest).
2. Run it. Windows may show "Windows a protégé votre ordinateur": the installer is not code-signed yet, so click
   **Informations complémentaires › Exécuter quand même**. You can check the download first, as shown below.
3. Telly installs for the current user (no admin rights), opens a 5-step welcome, then the TV.

Windows 10 or 11, 64-bit. To remove it: Réglages › Désinstaller Telly, or Windows Settings › Apps.
The full walk-through is in [Install Telly for someone](docs/tutorials/install-for-someone.md).

To check a download, compare it with the release's `SHA256SUMS.txt`, then verify its build provenance, signed by the
release workflow (SLSA Build Level 2):

```powershell
gh release download -R GregoireF/telly -p Telly-win-Setup.exe -p SHA256SUMS.txt   # latest release
(Get-FileHash Telly-win-Setup.exe).Hash -eq ((Select-String -SimpleMatch Telly-win-Setup.exe SHA256SUMS.txt).Line -split ' ')[0]
gh attestation verify Telly-win-Setup.exe -R GregoireF/telly
```

## Quick start

Once installed, Telly opens on the TV. The everyday keys:

| Key | What it does |
|---|---|
| `0`–`9` | Go to a channel by its number |
| ◀ ▶ | Previous / next channel |
| ▲ ▼ | Open the strip, change category |
| `G` | Guide des chaînes |
| `+` `−` `M` | Volume, mute |
| `F1` | Aide à distance (remote help) |
| `R` | Réglages |
| `Échap` | Back; on the Accueil, "Fermer Telly ?" |

Every key, mouse gesture and shortcut: [Keyboard and mouse](docs/reference/keyboard-and-mouse.md).

## How it works

```mermaid
flowchart LR
    list["channels.json<br>(curated in this repository)"] --> nightly["Nightly workflow<br>tests every stream,<br>signs with Ed25519"]
    nightly --> branch[("channels branch<br>channels.json + .sig + report")]
    branch -->|"downloaded at start,<br>signature checked"| telly["Telly on the PC"]
    telly -->|"resolves official APIs<br>(France TV, Arte, TF1, Dailymotion)"| player["LibVLC or libmpv<br>by channel family"]
    releases[("GitHub Releases")] -->|"silent updates<br>(Velopack)"| telly
```

Telly is a WPF app on .NET 10 with 2 playback engines chosen by channel family, LibVLC and the LGPL libmpv (which
plays France Télévisions and Dailymotion), WebView2 for the pages that need the broadcaster's own web player, and
Velopack for installs and updates. The [architecture](docs/explanation/architecture.md) and the
[decision records](docs/adr/README.md) explain why.

## Channels and sources

Telly only plays **free, official streams**: a broadcaster's own player API, its published HLS stream, or a free
FAST channel. No paid or DRM-protected content, no restreams of unknown origin. Every channel in
[`channels.json`](src/Telly.App/channels.json) says where its stream comes from, and the nightly
[report](https://github.com/GregoireF/telly/blob/channels/report.md) shows which ones work today and the best
picture each source offers. Why: [Channel sources](docs/explanation/channel-sources.md).

## Privacy

Telly has no account and sends nothing about you. Its only network calls are the streams themselves, the signed
channel list and the update feed on GitHub, the TV guide ([xmltvfr.fr](https://xmltvfr.fr)), and the weather
([Open-Meteo](https://open-meteo.com), which only receives the town you typed). The journal of cuts and plays stays
on the PC, for 30 days.

## Build from source

Windows with the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0):

```powershell
git clone https://github.com/GregoireF/telly
cd telly
dotnet test                        # 200+ tests, no network needed
dotnet run --project src/Telly.App # the Debug build
```

[Set up a development environment](docs/tutorials/develop-telly.md) covers the scripts, the coverage gate and the
test hooks.

## Documentation

The [docs](docs/README.md) follow [Diátaxis](https://diataxis.fr/): tutorials to start, how-to guides for one task,
reference to look things up, explanation for the why. Diagrams are [Mermaid](https://mermaid.js.org/).

- **Tutorials**: [install Telly for someone](docs/tutorials/install-for-someone.md),
  [develop Telly](docs/tutorials/develop-telly.md)
- **How-to**: [help remotely](docs/how-to/help-remotely.md), [add or fix a channel](docs/how-to/add-or-fix-a-channel.md),
  [release a version](docs/how-to/release.md), [rotate the signing key](docs/how-to/rotate-the-signing-key.md),
  [troubleshoot](docs/how-to/troubleshoot.md)
- **Reference**: [keyboard and mouse](docs/reference/keyboard-and-mouse.md),
  [channel format](docs/reference/channel-format.md), [files and folders](docs/reference/files-and-folders.md),
  [command line](docs/reference/command-line.md), [workflows](docs/reference/workflows.md)
- **Explanation**: [why Telly](docs/explanation/why-telly.md), [architecture](docs/explanation/architecture.md),
  [the signed channel list](docs/explanation/signed-channel-list.md), [picture quality](docs/explanation/picture-quality.md),
  [channel sources](docs/explanation/channel-sources.md), [designing for an elderly viewer](docs/explanation/design.md)

What comes next is on the [roadmap](docs/ROADMAP.md).

## Acknowledgements

[LibVLC / LibVLCSharp](https://code.videolan.org/videolan/LibVLCSharp) (VideoLAN), [mpv](https://mpv.io) and FFmpeg,
[Velopack](https://velopack.io), [NSec](https://nsec.rocks) and libsodium,
[iptv-org](https://github.com/iptv-org/iptv) for the public catalog the free channels were checked against,
[xmltvfr.fr](https://xmltvfr.fr) for the TV guide, [Open-Meteo](https://open-meteo.com) for the weather, and
[Unsplash](https://unsplash.com) photographers for the backgrounds.

## Security

Report a vulnerability privately, as the [security policy](https://github.com/GregoireF/telly/security/policy) describes,
never in a public issue. [Install](#install) shows how to check a download.

## Contributing

[Set up a development environment](docs/tutorials/develop-telly.md) gets you building and testing; the fleet's
[contributing guide](https://github.com/GregoireF/.github/blob/main/CONTRIBUTING.md) lists what a pull request needs.
Questions go to the [support guide](https://github.com/GregoireF/.github/blob/main/SUPPORT.md).

## License

[Apache-2.0](LICENSE); v1.0.0 and earlier releases stay under MIT. Third-party components and their licenses: [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES.md). Channel names and logos belong to their owners; Telly only plays streams they publish for free.
