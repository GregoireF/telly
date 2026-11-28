# Picture quality

"The picture is better on my phone" is a fair complaint, and it usually has nothing to do with the player. This page
explains what decides how sharp Telly's picture is, in the order that matters.

## 1. The source decides the ceiling

An HLS stream comes as a list of variants: the same live at several sizes and bitrates. No player can show more than
the best variant of the address it was given. When BFMTV looked blurry, the official `bfmtv.com` address offered
**960×540 at 1.7 Mb/s at best**, while the address SFR TV (the group's distributor) publishes offers
**1920×1080 at 6.5 Mb/s**. Switching the source, not the player, fixed it.

So the channel list prefers, for each channel, the clean source with the highest variant, and keeps the other as a
`backup`. The nightly [report](https://github.com/GregoireF/telly/blob/channels/report.md) has a « Meilleure image »
column, and its summary counts the sources below 720p: a source that loses quality shows up the next morning.

## 2. Telly asks for the best variant, under a ceiling

LibVLC's default adaptive logic starts low and climbs slowly, so every channel used to start blurry. Telly sets
`adaptive-logic=highest`: it starts straight at the best variant **under a ceiling** (`adaptive-maxheight`) worked
out by [`Quality`](../../src/Telly.Core/Quality.cs):

```mermaid
flowchart LR
    pc["What this PC handles<br>(e.g. 1080p)"] --> cap(("ceiling"))
    pref["Réglages › Qualité de l'image<br>Automatique, Moyenne…"] --> cap
    trouble["Recent trouble:<br>3 freezes within a minute = one step down"] --> cap
    calm["10 quiet minutes<br>= one step back up"] --> cap
    cap --> vlc["LibVLC picks the best variant under it"]
```

« Passer en mode léger » forces the lowest step until Telly restarts.

## 3. Decoding and scaling

LibVLC decodes on the graphics card when it can (`avcodec-hw=any`), which a weak PC needs for 1080p. A smaller
picture is enlarged by the GPU's best scaler (`d3d11-upscale-mode=super`), which uses the card's super-resolution when
it has one. It cannot invent detail, but it avoids the blur of a plain stretch.

## 4. Measure, do not guess

Ten seconds after a channel starts (once the adaptive logic has settled), Telly writes the real size of the picture to
the journal: `image 1920×1080 · plafond 1080p`. The Diagnostic screen shows it too, as « Image du direct ». Measured
on 27 November 2026:

| Channels | Best picture |
|---|---|
| France 2, 3, 4, 5; BFMTV and BFM Business (SFR); L'Équipe; RMC Story, Découverte, Life; BFM 2; TV5Monde; the FAST film channels | 1080p |
| Arte, Euronews, Le Figaro TV, Automoto, LCI | 720p |
| CNews, franceinfo (Dailymotion, on libmpv) | 1080p |

## When the player is the limit

Some sources play better on one engine than the other, so Telly uses two ([ADR 0011](../adr/0011-playback-engine.md)).
Measured on 78 channels inside Telly: libmpv starts France Télévisions' lives (AES and server-side ads) in about 2 s
instead of 4 to 6, and plays Dailymotion's in 1080p, CMAF included (LibVLC got 480p, or nothing on CMAF days); LibVLC
zaps 1 to 2 s faster on everything else. Each family plays on the engine that won it. Without libmpv, LibVLC plays
everything and a CMAF live opens the broadcaster's own player ([ADR 0008](../adr/0008-official-player-for-cmaf.md)).