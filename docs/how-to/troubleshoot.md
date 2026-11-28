# Troubleshoot

Use this over a [Quick Assist session](help-remotely.md), or on your own PC. Start with the two tools Telly keeps
for the helper:

- **Diagnostic** (`Ctrl+Shift+D`, or Réglages › Aide et diagnostic): version, date of the channel list, a speed
  test, cuts of the day, the PC's quality ceiling, the size of the picture playing now, then the journal.
- **The journal**: one file per day in `%APPDATA%\Telly\journal` (30 days), one line per event: `play`, `picture`,
  `stall`, `reconnect`, `unavailable`, `backup`, `fallback`, `help`, `update`…

## A channel cuts or never starts

1. Look at the journal lines for that channel.
   - `stall` then `reconnect`: the stream stopped; Telly retried. Many of them on one channel only: the source.
   - `backup`: Telly switched to the channel's second source.
   - `fallback`: the stream refused Telly's player, so the official web page opened instead.
   - `unavailable`: five tries failed; Telly tries again once a minute.
2. Compare with other channels. If all cut, it is the connection: the Diagnostic's speed test tells.
3. If one channel fails for everyone, its address probably changed: [fix it](add-or-fix-a-channel.md). The nightly
   [report](https://github.com/GregoireF/telly/blob/channels/report.md) shows whether the source answers.

## The picture is blurry

1. Read `picture` in the journal (or « Image du direct » in the Diagnostic): `image 960×540` is what the source sends.
2. If it is far below the `plafond` written next to it, the **source** is the limit: look for a better one
   ([picture quality](../explanation/picture-quality.md)). BFMTV went from 540p to 1080p that way.
3. If `plafond` itself is low, Réglages › « Qualité de l'image » is not on « Automatique », or the PC's ceiling is low, or Telly
   stepped down after cuts (it climbs back after ten quiet minutes).

## Help does not open

See [Help someone remotely](help-remotely.md#if-a-step-fails).

## Telly shows « Telly a eu un souci »

It caught an unexpected error and restarts by itself. The details are in `%APPDATA%\Telly\startup-error.log` or
`diagnostic.log`: copy them into an issue.

## Start over

Réglages › Désinstaller Telly, then « Garder vos chaînes ? » › **Non, tout effacer**, and install again. Or answer
**Oui, les garder** to keep favourites, added lists and settings for the next install.
