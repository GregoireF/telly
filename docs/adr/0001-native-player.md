# 0001 · A native WPF app with LibVLC

- Status: accepted, 2026-11-25
- Deciders: the maintainer

## Context

The viewer's PC is modest and runs Windows 10 or 11. The channels' websites freeze on it because they load video,
adverts, trackers and consent scripts at once. The streams themselves are standard HLS, DASH or audio, and the same
open-source tools that read them (streamlink, yt-dlp) show how to get their addresses from the broadcasters' APIs.

Options: a web app or a kiosk browser; an Electron app; a native app with a real media player.

## Decision

A native Windows app in C#/WPF, with **LibVLC** (LibVLCSharp) for playback and **WebView2** only for the channels
that exist solely as an official web player. The logic lives in a UI-free library (`Telly.Core`) so it can be tested.

## Consequences

- Hardware decoding and a fraction of the website's load; reconnection and quality are under Telly's control.
- WPF cannot draw over a native video surface: the interface is a separate transparent window that follows the TV
  window (see [architecture](../explanation/architecture.md)).
- Windows only. An Android version would share `channels.json` but not the code (see the [roadmap](../ROADMAP.md)).
- LibVLC 3 lags behind browsers on new formats (CMAF): see [0008](0008-official-player-for-cmaf.md).
