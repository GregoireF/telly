# 0005 · No account, no telemetry

- Status: accepted, 2026-11-25
- Deciders: the maintainer

## Context

The helper needs to know what went wrong ("it cut last night") without being there. Collecting usage remotely would
answer that, at the cost of the viewer's privacy and of a server to run.

## Decision

- No account, no analytics, no crash reporting service.
- A **local journal**: one file per day in `%APPDATA%\Telly\journal`, 30 days, one line per event (plays, picture size,
  cuts, reconnections, backup and fallback, help, updates). The **Diagnostic** screen (`Ctrl+Shift+D`) summarises it.
- Network calls are limited to the streams, the signed list and the update feed on GitHub, the TV guide
  (xmltvfr.fr) and the weather (Open-Meteo, which receives only the town typed).

## Consequences

- The helper reads the journal during a Quick Assist session; nothing is known otherwise.
- Problems that hit many users are seen through the nightly report and issues, not through telemetry.
