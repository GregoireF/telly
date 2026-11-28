# Decision records

Each record keeps one decision: the context, what was decided, and what it costs. A decision is never edited
afterwards; a new record supersedes it.

| # | Decision | Status |
|---|---|---|
| [0001](0001-native-player.md) | A native WPF app with LibVLC, not a web or Electron app | Accepted |
| [0002](0002-velopack-and-github-releases.md) | Velopack, GitHub Releases, silent updates, unsigned binaries for now | Accepted |
| [0003](0003-signed-channel-list.md) | One curated channel list, tested nightly, signed with Ed25519, published on a branch | Accepted (supersedes the P-256 signature) |
| [0004](0004-official-sources-only.md) | Free, official sources only, and an honest client identity | Accepted |
| [0005](0005-no-telemetry.md) | No account, no telemetry: a local journal | Accepted |
| [0006](0006-quick-assist-bridge.md) | Remote help through Quick Assist, the code typed in Telly | Accepted |
| [0007](0007-one-channel-list.md) | One `channels.json`, no local or override files | Accepted |
| [0008](0008-official-player-for-cmaf.md) | The broadcaster's player for streams LibVLC 3 cannot read | Accepted; since 0011, only when libmpv is unavailable |
| [0009](0009-best-variant-and-backup-sources.md) | Best variant under a ceiling, quality by source choice, backup sources | Accepted |
| [0010](0010-dotnet-10.md) | .NET 10 LTS before the first public release | Accepted |
| [0011](0011-playback-engine.md) | Playback engines: LibVLC and libmpv, by channel family | Accepted |
