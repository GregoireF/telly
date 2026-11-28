# 0004 · Official sources only, honest identity

- Status: accepted, 2026-11-25; identity rule extended on 2026-11-27
- Deciders: the maintainer

## Context

Public IPTV lists offer almost every French channel, mostly through restreams of unknown origin. Some broadcasters
serve better streams to some clients (a 720p franceinfo for iPhones on Dailymotion). Some CDNs tie a stream's token to
the client that asked for it.

## Decision

- Telly plays only free, official streams: broadcasters' APIs, their or their distributors' published addresses, free
  FAST channels, official pages. No paid channels, no DRM circumvention, no ad blocking inside official players.
- Every channel records its `provenance`.
- Telly always presents its own identity, `Telly/1.0 (+https://github.com/GregoireF/telly)`, to every API and to
  LibVLC for every stream (one constant, `Net.UserAgent`). It never impersonates a browser or a phone.

## Consequences

- Fewer channels than public lists, but channels that keep working and that the project can stand behind.
- CNews and franceinfo stay at 480p on Dailymotion; better sources are on the [roadmap](../ROADMAP.md).
- One identity everywhere fixed LCI: TF1's CDN refused LibVLC's default identity (« … LibVLC/3.0.21 »).
