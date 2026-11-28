# Architecture

Telly is a Windows desktop app in C# on .NET 10, in two projects: the logic, and the windows.

```mermaid
flowchart TB
    subgraph App["Telly.App (WPF)"]
        Main["MainWindow<br>playback, keys, screens"]
        Overlay["OverlayWindow<br>Accueil, strip, guide, radio, help"]
        Glass["GlassWindow<br>frosted panel"]
        VLC["HybridPlayer<br>LibVLC · libmpv"]
        Web["WebView2<br>official players and pages"]
        Bridge["QuickAssistBridge<br>UI Automation"]
        Updates["Updates<br>Velopack"]
    end
    subgraph Core["Telly.Core (no UI, unit-tested)"]
        Store["ChannelStore + ChannelFeed<br>list, signature, cache"]
        Resolver["Resolver + StreamCache<br>France TV, Arte, TF1, Dailymotion"]
        Health["PlaybackHealth + Quality<br>retries, ceiling, backup"]
        Nav["RowNavigator, Lineup, NumberEntry"]
        Data["Epg + GuideSearch, Weather, UserLists, Journal, Prefs"]
    end
    Main --> Overlay --> Glass
    Main --> VLC
    Main --> Web
    Main --> Bridge
    Main --> Core
    Overlay --> Nav
```

## Why two projects

`Telly.Core` holds every decision that can be tested without a window: which list to trust, how to turn a channel
into an address, when to retry, which quality to ask for, where the focus goes. It has no WPF reference and the CI
requires 80 % of its lines covered. `Telly.App` is the thin part that draws and plays.

## Why three windows

A video drawn by LibVLC or WebView2 is a native surface: WPF cannot draw on top of it ("airspace"). So the interface
is a separate transparent window (`OverlayWindow`) that follows the TV window, with a third one between them
(`GlassWindow`) for the frosted panels. The chain of owners TV → glass → overlay keeps them stacked and moving
together. Keyboard focus always goes back to the TV window, which routes keys to the overlay; Telly never takes the
keyboard from another app ([`FocusPolicy`](../../src/Telly.Core/FocusPolicy.cs)), which matters during remote help.

## From a key press to a picture

```mermaid
sequenceDiagram
    actor V as Viewer
    participant M as MainWindow
    participant R as Resolver
    participant API as Broadcaster API
    participant P as LibVLC / WebView2
    participant H as PlaybackHealth
    V->>M: types 13
    M->>R: resolve BFMTV (failures so far: 0)
    R-->>M: HLS address (or backup, or official player)
    M->>P: play, best variant under the ceiling, Telly's own user agent
    loop every second
        M->>H: did the picture move?
        H-->>M: started / frozen / retry now / step down
    end
    M->>M: journal: picture 1920×1080
```

- **Resolving** turns an entry of [`channels.json`](../reference/channel-format.md) into something playable: a direct
  address, the address a broadcaster's player API returns, or, for a live LibVLC cannot read, the broadcaster's own
  web player. All requests, and LibVLC itself, carry the same identity `Telly/1.0`: some CDNs tie a stream's token to
  the client that asked for it.
- **Zapping fast**: once a channel plays, the addresses of the channels ◀ ▶ lead to are resolved in the background and
  kept 90 s ([`StreamCache`](../../src/Telly.Core/StreamCache.cs)); the journal line `ready` gives each zap's time to the
  first picture (VLC's video-output event), which `build/check-playback.ps1` reports.
- **Watching** is a one-second watchdog: no picture after 8 s, or frozen for 15 s, is a failure; a freeze of 3 s
  counts toward stepping the quality down ([picture quality](picture-quality.md)).
- **Retrying** follows [`PlaybackHealth`](../../src/Telly.Core/PlaybackHealth.cs): at once and quietly, then a
  « Reconnexion » screen with a countdown, the backup source in turn, the official page when a CDN refuses the
  player, a pause of 30 s when there is no network at all, and once a minute when the channel is down.

## Start-up

1. The list: the last downloaded list whose Ed25519 signature was verified, else the one shipped with this version
   ([signed channel list](signed-channel-list.md)), plus the lists the viewer added.
2. The window goes full screen, the last channel starts; a start-up screen covers the wait.
3. In the background: a new channel list, the TV guide (if older than 12 h), the weather, the added lists' links, and
   two minutes later the update check.

## Libraries

| Library | For |
|---|---|
| LibVLCSharp + VideoLAN.LibVLC.Windows 3.0 | Playback of most channels and the radios: HLS, DASH, Icecast, hardware decoding, GPU upscaling |
| Microsoft.Web.WebView2 | Official players and pages, in TV mode ([`TvMode.js`](../../src/Telly.App/TvMode.js)) |
| Velopack | Install, delta updates, uninstall, per user |
| NSec (libsodium) | Ed25519 verification of the channel list |

The choices and what they cost are in the [decision records](../adr/README.md).
