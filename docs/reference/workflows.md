# Workflows

Every workflow in [`.github/workflows`](../../.github/workflows) pins its actions to a commit, starts with no
permissions (`permissions: {}`) and grants each job only what it needs. Repository settings, environments and secrets
are managed as code in the maintainer's IaC repository.

| Workflow | When | What it does | Guards |
|---|---|---|---|
| `ci` | Pull request, push to `main` | `format and style` (`dotnet format`); `build, tests and coverage` (80 % of `Telly.Core`'s lines); `installer` (packs a test version, installs, uninstalls keeping the channels, reinstalls, uninstalls erasing everything); `ci passed` gathers them | Required check before merging |
| `channels` | Every night at 03:30 UTC, on a change of `channels.json` or of the check script, by hand | Tests every stream (and its backup), notes the best picture, signs the list with Ed25519, publishes it on the `channels` branch with `report.md` | Runs in the `channels` environment, the only place with `CHANNELS_SIGNING_KEY` (main only) |
| `release` | A `vX.Y.Z` tag | `build` (read-only): tests and coverage, Velopack pack with deltas, real install test, `SHA256SUMS`, build provenance attestation. `publish`: GitHub Release | `publish` waits for the `release` environment's approval |
| `codeql` | Pull request, push to `main`, weekly | CodeQL analysis of the C# code and of the workflows | Runs once the repository variable `CODE_SCANNING` is `true` |
| `zizmor` | Pull request, push to `main` | Audits the workflows themselves: zizmor (injections, permissions, cache poisoning) and actionlint (syntax, expressions) | Required check |
| `scorecard` | Weekly, push to `main` | OpenSSF Scorecard | The README badge |
| `dependency-review` | Pull request | Blocks a pull request that adds a dependency with a known vulnerability (moderate or worse) | Required check |
| `pr-title` | Pull request | Titles follow the ship-it conventions: gitmoji + Conventional Commits type | Required check |
| `labels` | Its own change on `main`, by hand | Labels as code (`ship sync`) | |
| `triage` | Pull request, hourly | Labels and first triage, without `pull_request_target` | |
| `stale` | Daily | Conservative housekeeping of issues and pull requests that went quiet | |

[Dependabot](../../.github/dependabot.yml) proposes updates of NuGet packages and pinned actions.

## The `channels` branch

The nightly workflow never writes to `main` (protected, no bypass). It publishes on `channels`, a branch that only
holds the latest signed list:

| File | What |
|---|---|
| `channels.json` | The list, byte for byte what was signed |
| `channels.json.sig` | Ed25519 signature, base64 (64 bytes) |
| `report.md` | Per channel: state, best picture, backup state, host |

Installed copies download `https://raw.githubusercontent.com/GregoireF/telly/channels/channels.json` and its `.sig`.
