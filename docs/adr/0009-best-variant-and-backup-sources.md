# 0009 · Best variant, quality by source, backup sources

- Status: accepted, 2026-11-27
- Deciders: the maintainer

## Context

BFMTV looked far worse in Telly than on a phone. LibVLC already asked for the best variant; the official address
simply topped out at 960×540, while the distributor's (SFR TV) offered 1920×1080. The `backup` field existed in the
format but nothing used it.

## Decision

- LibVLC starts at the **best variant** (`adaptive-logic=highest`) under a ceiling from the PC, the Réglages and recent
  trouble ([picture quality](../explanation/picture-quality.md)).
- Quality is improved **at the source**: each channel uses the clean source with the highest variant.
- A channel may have a **`backup`** direct stream: after the main source failed twice (the quiet retry included),
  Telly alternates between backup and main. BFMTV and BFM Business keep their official addresses as backups.
- Quality is **measured**: the real picture size goes to the journal and the Diagnostic; the nightly report notes the
  best variant of every source and counts those below 720p.

## Consequences

- BFMTV and BFM Business went from 540p to 1080p, with the official stream behind them.
- A source that loses quality, or stops, is visible the next morning in the report.
