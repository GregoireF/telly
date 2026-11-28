# 0002 · Velopack, GitHub Releases, silent updates

- Status: accepted, 2026-11-26
- Deciders: the maintainer

## Context

The viewer cannot install updates, and the helper should not have to. Installing must not need administrator rights.
Code signing (Azure Trusted Signing or an OSS signing service) costs money or a validation process that was not
available for the first release.

## Decision

- **Velopack** installs Telly per user in `%LOCALAPPDATA%\Telly`, with an `Update.exe` that updates and uninstalls.
- Releases are published on **GitHub Releases** from a `vX.Y.Z` tag, after a maintainer approves the `release`
  environment. Each release carries `SHA256SUMS` and a GitHub build-provenance attestation.
- Updates are **silent**: checked two minutes after start then every six hours, downloaded in the background, installed
  when Telly closes or during the inactivity pause. The next start says « Telly a été mis à jour ».
- Binaries are **not code-signed** for now.

## Consequences

- No admin rights, small delta updates, nothing for the viewer to do.
- Windows SmartScreen warns on first install; the [install tutorial](../tutorials/install-for-someone.md) explains
  « Exécuter quand même » and how to verify the attestation. Code signing is on the [roadmap](../ROADMAP.md).
- Uninstalling goes through Telly's own screen (keep or erase the channels) or Windows Settings.
