# Channel sources

Public IPTV lists are full of French channels. Most of their addresses are restreams: someone re-broadcasts a channel
from a server of unknown origin, often an IP address and a port. They work for a while, then vanish, and they carry
whatever their operator wants to put in them. Telly does not use them. Every channel says where it comes from
(`provenance`), and every source belongs to one of these classes:

| Class | Example | Played by |
|---|---|---|
| The broadcaster's own player API | France Télévisions (`k7.ftven.fr`), Arte, TF1 (`mediainfo`), Dailymotion on the broadcaster's verified account | LibVLC, or the broadcaster's player |
| An address the broadcaster or its distributor publishes | BFM's and SFR TV's CDN, TV5Monde, Euronews, France 24 | LibVLC |
| A free FAST channel | Rakuten TV, Pluto TV, Samsung TV Plus channels | LibVLC |
| The official live page | Public Sénat, LCP | WebView2, in TV mode |

## What Telly refuses

- **Restreams of unknown origin.** A raw IP address, a domain that is neither the broadcaster nor a known
  distributor or FAST platform.
- **Paid or DRM-protected channels.** A TF1 answer that requires DRM is a failure, and the official page opens.
  Telly never tries to get around a protection.
- **Ad blocking inside official players.** The official page or player is shown as it is; Telly only refuses cookie
  consent and puts the player full screen ([`TvMode.js`](../../src/Telly.App/TvMode.js)).
- **Pretending to be someone else.** Telly sends its own identity, `Telly/1.0 (+https://github.com/GregoireF/telly)`,
  to every API and stream. It does not dress up as a browser or a phone to unlock a better stream (a 720p franceinfo
  is available to iPhones only on Dailymotion: Telly takes the 480p it is given; see the [roadmap](../ROADMAP.md)).

## Lists the viewer adds

The viewer (or their helper) can add any M3U list or link: by `Ctrl+V`, by dropping a file, or in Réglages › Listes
ajoutées. Those channels are theirs, numbered from 1000, and never published. Telly reads them tolerantly (Kodi and
VLC syntaxes, per-stream headers), merges channels known under different names, and hides children's channels from
them, as it does from its own list.

## Where the list was checked against

The free channels were cross-checked with the public [iptv-org](https://github.com/iptv-org/iptv) catalogue and the
broadcasters' own sites; each entry records the host and the date it was tested. The nightly workflow checks them
again every day.
