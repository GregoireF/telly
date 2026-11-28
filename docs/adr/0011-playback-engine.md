# 0011 · Playback engines: LibVLC and libmpv, by channel family

- Status: accepted, 2026-11-27
- Deciders: the maintainer

## Context

Two families of sources played badly on LibVLC 3: France Télévisions' lives (HLS with AES-128 and server-side
advertising) started in 4 to 6 s, and Dailymotion's lives came in 480p, or not at all on the days CNews is served as
CMAF (fMP4 with a separate audio track), when Telly had to open the official player instead
([0008](0008-official-player-for-cmaf.md)). VLC 4 is unreleased; mpv is stable, built on FFmpeg, and exists as an
LGPL library.

## Measured

**Outside Telly** (`build/bench-players.ps1`, each engine's own executable, 12 channels): VLC 3 played 11, the VLC 4
nightly 9 (no picture on France TV and LCI), mpv 12 with no stall. VLC 4 was not pursued.

**Inside Telly** (`build/check-playback.ps1`, 78 TV channels, the same app with `--engine vlc` then `--engine mpv`,
27 November 2026, one PC, one connection):

| | LibVLC 3 | libmpv (LGPL) |
|---|---|---|
| Channels that play | 73 | **74** |
| First picture, median / 9 in 10 under | **1.4 s / 2.8 s** | 2.6 s / 4.0 s |
| Stalls | 12 | **7** |
| France 2, 3, 5 | 4.1–6.0 s | **2.2–2.7 s** |
| CNews | official page (CMAF) | **1080p, 1.4 s** |
| franceinfo | 480p | **1080p** |
| Pluto TV and FAST channels (about 25) | **1.4–2.0 s** | 3.0–4.5 s |

Tuning libmpv's start (probe size, initial cache) moved single runs by less than their own noise (±1 s).

## Decision

**Each family gets the engine that won it** ([`EnginePolicy`](../../src/Telly.Core/EnginePolicy.cs)):

- **libmpv** for France Télévisions (`francetv`) and Dailymotion (`dailymotion`);
- **LibVLC 3** for everything else, and for radio.

[`HybridPlayer`](../../src/Telly.App/Playback/HybridPlayer.cs) holds both behind one `IPlayer`; libmpv is created on
the first channel that needs it. `--engine vlc|mpv` forces one engine (tests, support). If libmpv is missing or fails
to start, LibVLC plays everything, CMAF lives going to the official player as before.

libmpv is the **LGPL build** of zhongfly/mpv-winbuild, pinned by release and SHA-256 in
[`build/get-libmpv.ps1`](../../build/get-libmpv.ps1), shipped as a separate DLL next to `Telly.exe`, never committed
(about 100 MB), listed in [THIRD-PARTY-NOTICES](../../THIRD-PARTY-NOTICES.md).

## Consequences

- France TV starts about twice as fast; CNews and franceinfo play in 1080p, CMAF days included; fewer stalls.
- Zapping on most channels keeps LibVLC's speed.
- The installer grows by about 100 MB, and two engines are maintained behind one small interface.
- libmpv chooses one quality when a stream opens and does not switch during a live: Telly turns its height ceiling
  into a bitrate ceiling (`hls-bitrate`) and, after cuts, restarts one step lower, as it does for radio. To be checked
  on a weak connection (roadmap).
- Zapping between the families switches engines; measured without failure or extra delay.
