# 0007 · One channel list

- Status: accepted, 2026-11-27
- Deciders: the maintainer

## Context

To try channels while reviewing the list, two extra files were tried: `channels.local.json` (the maintainer's private
channels, Debug builds only) and `channels.global.json` (overrides applied on top of `channels.json`, reloaded live).
They split the truth across three files and three sets of rules, in the app and in the nightly script.

## Decision

Everything is in **`src/Telly.App/channels.json`**. Channels to keep are added there (Automoto and 31 were moved in);
the override and local files, their code and their tests are removed. A channel is tried with the Debug build and the
test hooks (`--channel`, `--window`) before its pull request.

## Consequences

- One file to review, one set of rules, the same list in the app and in the signed nightly list.
- No live reload while editing: restart the Debug build after a change.
- Private channels belong in an added list (Réglages › Listes ajoutées), which is never published.
