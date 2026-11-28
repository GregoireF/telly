# Roadmap

No dates: Telly is maintained for one viewer first, and things ship when they are right. Issues and milestones on
GitHub track the details.

## 1.0: done

- Full-screen TV on the last channel, Accueil, strip, guide (xmltvfr.fr), radio, favourites, weather.
- About 90 free channels and radios from official sources; the best variant under a ceiling; backup sources.
- Self-healing playback: quiet retry, reconnection screen, backup, official page, offline wait.
- Two playback engines by channel family: LibVLC, and the LGPL libmpv for France TV and Dailymotion (1080p, CMAF).
- Remote help: the code typed in Telly and written into Quick Assist.
- Silent updates (Velopack, GitHub Releases), per-user install, uninstall that can keep the channels.
- Local journal and Diagnostic; no telemetry.
- .NET 10 LTS; 200+ tests, 80 % coverage gate on the logic; signed release provenance.

## Next

- **Code-sign the installer and the app** (Azure Trusted Signing or an OSS signing service), so SmartScreen stops
  warning on first install.
- **Better sources for CNews and franceinfo**, today at 480p on Dailymotion. franceinfo exists in 1080p through France
  Télévisions' API, but its CDN refused Telly's player on 2026-11-27; to investigate rather than to work around.
- **Open question: client identity on Dailymotion.** Dailymotion serves franceinfo in 720p to iPhones. Telly keeps its
  honest identity ([ADR 0004](adr/0004-official-sources-only.md)); revisit only if Dailymotion documents it.
- **libmpv on a weak connection**: it does not switch quality during a live; check that Telly's ceiling and its
  restart one step lower keep France TV and Dailymotion smooth on a phone hotspot ([ADR 0011](adr/0011-playback-engine.md)).
- **A UI test pass** on the overlay (key routing per screen, focus with Quick Assist), today checked by hand and with
  `--keys`.
- **Accessibility**: UI Automation names on tiles for screen readers.

## Later

- An English interface (Telly is French first).
- Other countries' free channels: the list format already allows it.
- An Android TV / phone version sharing `channels.json`.
- Moving to the next .NET LTS before .NET 10's end of support (November 2028).
