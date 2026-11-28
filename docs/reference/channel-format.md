# Channel format

Telly's channels are in [`src/Telly.App/channels.json`](../../src/Telly.App/channels.json). The nightly workflow
publishes the same file, signed, on the `channels` branch ([how](../explanation/signed-channel-list.md)).

```json
{
  "version": 1,
  "note": "Numbers follow the French TNT below 200. 200+: curated FAST/official channels by category.",
  "channels": [
    {
      "id": "bfmtv",
      "number": 13,
      "name": "BFMTV",
      "kind": "tv",
      "type": "hls",
      "url": "https://ncdn-live-bfm.pfd.sfr.net/shls/LIVE$BFM_TV/index.m3u8?end=END&start=LIVE",
      "backup": "https://live-cdn-stream-euw1.bfmtv.bct.nextradiotv.com/master.m3u8",
      "fallbackPage": "https://www.bfmtv.com/en-direct/",
      "provenance": "SFR TV distribution CDN (Altice): up to 1080p. Backup: the bfmtv.com master, 540p max.",
      "category": "Info",
      "logo": "https://i.imgur.com/YJCcczD.png"
    }
  ]
}
```

## Fields

| Field | Required | Meaning |
|---|---|---|
| `id` | yes | Unique, stable identifier. Favourites and the last channel are saved by id. |
| `number` | yes | Unique number typed on the keyboard. TNT numbers below 100, radios 101–199, curated channels 200 and up. |
| `name` | yes | Name shown on tiles, cards and the guide. |
| `kind` | yes | `tv` or `radio`. |
| `type` | yes | How `url` is played, see below. |
| `url` | yes | The stream, or the identifier the `type`'s API expects. |
| `category` | yes | One of the pills: `Info`, `Chaînes TNT`, `Films & séries`, `Radio`. (`Favoris` is the viewer's own.) |
| `provenance` | yes | Where the stream comes from and when it was checked. Shown nowhere; it is for reviewers. |
| `backup` | no | A second direct stream (`https://`, HLS). Tried after the main one failed twice, then in turn with it. |
| `fallbackPage` | no | The official live page, opened in the web view when the broadcaster's CDN refuses the player. |
| `logo` | no | `https://` image; cached on the PC after the first download. |
| `low` / `high` | no | Radio only: lighter and better streams; `url` is the medium one. |
| `family` | no | Radio only: `Info`, `Musique` or `Culture`, for the Radio screen's filters. |
| `tvgId` | no | XMLTV id, to find the channel in the TV guide when its `id` is not the guide's. |
| `userAgent` / `referrer` | no | HTTP headers a source requires (as in M3U `#EXTVLCOPT`). Telly otherwise sends its own identity. |
| `sourceClass`, `labels` | no | Review notes (e.g. `to-confirm`). |

## Types

| `type` | `url` holds | Played by |
|---|---|---|
| `hls` | an HLS address (`.m3u8`) | LibVLC, best variant first |
| `audio` | an audio stream (Icecast, AAC/MP3) | LibVLC |
| `francetv` | the France Télévisions live id (uuid) | the `k7.ftven.fr` player API, then libmpv |
| `arte` | a language (`fr`) | the Arte player API, then LibVLC |
| `tf1` | a TF1 live id (`L_LCI`) | the TF1 `mediainfo` API (DASH), then LibVLC |
| `dailymotion` | a video id of the broadcaster's verified account | the Dailymotion metadata API, then libmpv (CMAF included) |
| `page` | the official live page | WebView2, in TV mode (full-screen player, consent refused) |

## Rules checked by the tests

- `id` and `number` are unique.
- `category` is one of the pills.
- Direct addresses (`hls`, `audio`, `page`) and logos are `https://`, except the ids listed in
  `ChannelFeed.HttpOnly` (hosts with no https at all, kept on purpose).
- Every `backup` is a direct `https://` stream.
- No children's channels.
- The main TNT channels keep their real numbers (2 France 2, 13 BFMTV, 14 CNews, 21 L'Équipe…).

An installed Telly also refuses a downloaded list with fewer than 20 channels, or with a plain `http://` address
outside `ChannelFeed.HttpOnly`.
