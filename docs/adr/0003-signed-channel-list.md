# 0003 · A signed channel list, tested nightly

- Status: accepted, 2026-11-26; signature scheme changed to Ed25519 on 2026-11-27; on 2026-12-12 the
  private key moved from Doppler to the `CHANNELS_SIGNING_KEY` secret of the `channels` environment, written by
  GregoireF/iac from its SOPS files (Doppler is retired)
- Deciders: the maintainer

## Context

Stream addresses change without notice; a list shipped only with the app would break between releases. A list
fetched from the internet decides what Telly plays, so it must not be forgeable.

## Decision

- The list is `src/Telly.App/channels.json` on `main`, changed only through reviewed pull requests.
- The `channels` workflow tests every stream each night, signs the list and publishes it on the **`channels` branch**
  (`main` is protected and never written by a bot).
- The signature is **Ed25519** (NSec/libsodium). The private key is in Doppler `telly/ci`, read through a read-only
  `DOPPLER_TOKEN` that only the `channels` environment (from `main`) can use; the public key is built into Telly.
- Telly keeps a downloaded list only if the signature verifies, it has at least 20 channels and no plain `http://`
  address outside an explicit list; otherwise it keeps its last good list.

The first version signed with ECDSA P-256 / SHA-256, with the key as an HCP Terraform variable. Ed25519 replaced it:
deterministic signatures (no per-signature randomness to get wrong), small keys, one parameter-free scheme. Doppler
replaced the HCP variable to follow the maintainer's other repositories.

## Consequences

- A changed address is fixed on every installed copy the next day, with no release.
- Rotating the key needs a release ([how](../how-to/rotate-the-signing-key.md)).
- One more dependency (NSec, with libsodium's native library).
