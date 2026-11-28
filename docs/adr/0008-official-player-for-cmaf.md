# 0008 · The broadcaster's player for streams LibVLC 3 cannot read

- Status: accepted, 2026-11-27; narrowed by [0011](0011-playback-engine.md): Dailymotion now plays on libmpv, which reads CMAF, and the official player is only the fallback when libmpv is unavailable
- Deciders: the maintainer

## Context

On 2026-11-27, Dailymotion started serving the CNews live as **CMAF**: fMP4 video variants with the sound in a
separate rendition (`#EXT-X-MEDIA:TYPE=AUDIO,…,URI=…`, `#EXT-X-MAP`, `.m4s` segments). LibVLC 3.0 cannot play that
combination: the picture never started and Telly fell back to cnews.fr. L'Équipe, on the same platform, still uses
classic muxed TS. A local web page with hls.js was considered, but Dailymotion's CDN sends no CORS headers, so it would
need weakening the web view's security.

## Decision

When the Dailymotion master announces CMAF, the resolver returns the broadcaster's **official embed player**
(`geo.dailymotion.com/player.html?video=…`), shown full screen in WebView2; the browser engine reads CMAF natively.
Other lives stay on LibVLC. The test is on the manifest, so a channel switches back and forth by itself.

## Consequences

- CNews plays again, whichever format Dailymotion serves that day.
- In the web player, Dailymotion's own behaviour applies (its adverts, its quality choice).
- LibVLC 4 or a newer engine would read CMAF directly; see the [roadmap](../ROADMAP.md).
