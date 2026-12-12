# The signed channel list

Broadcasters change their stream addresses without warning. If the list of channels only shipped with the app, every
change would need a new version, and an elderly viewer's PC would show a dead channel until then. So the list lives
in this repository, is checked every night, and installed copies fetch it. Because it decides what Telly plays, it is
signed, and Telly refuses anything it cannot verify.

```mermaid
sequenceDiagram
    participant Repo as main branch<br>src/Telly.App/channels.json
    participant WF as channels workflow<br>(environment "channels")
    participant E as environment "channels"<br>secret CHANNELS_SIGNING_KEY
    participant B as channels branch
    participant T as Telly on a PC
    Repo->>WF: every night, or when the list changes
    WF->>WF: test every stream and its backup,<br>note the best picture
    E-->>WF: CHANNELS_SIGNING_KEY (Ed25519, in the step's environment only)
    WF->>B: channels.json + channels.json.sig + report.md
    T->>B: at start: channels.json and .sig
    T->>T: Ed25519 signature valid with the key built in?<br>at least 20 channels? https only?
    alt all good
        T->>T: keep it for the next start
    else anything wrong
        T->>T: keep the last good list (or the one shipped)
    end
```

## What the signature protects

The list is fetched from `raw.githubusercontent.com`. If that branch, the network or a DNS answer were tampered with,
someone could send Telly addresses of their choice. The signature makes that useless: the private key never touches
the repository, so a list Telly accepts can only come from the maintainer's key.

Telly also refuses a list that is *signed but suspicious*: fewer than 20 channels, or a plain `http://` address
(except the few hosts listed in `ChannelFeed.HttpOnly`, kept on purpose).

## Why Ed25519

The list was first signed with ECDSA P-256 over SHA-256. It is now **Ed25519** (EdDSA over Curve25519, SHA-512
inside), the scheme minisign, OpenSSH and the maintainer's own commit signatures use:

- **No secret randomness at signing time.** ECDSA needs a fresh random number for each signature, and a weak one
  leaks the key; Ed25519 is deterministic.
- **Small and fast**: 32-byte keys, 64-byte signatures, simple to verify.
- **Hard to misuse**: one curve, one hash, no parameters to choose.

.NET has no Ed25519 built in, so Telly verifies with [NSec](https://nsec.rocks), a thin layer over the audited
libsodium; [`build/sign-channels.cs`](../../build/sign-channels.cs) signs with the same library.

## Where the key lives

| Copy | Who can read it |
|---|---|
| `%USERPROFILE%\.telly\channels-signing-key.pem` | The maintainer's PC only |
| `CHANNELS_SIGNING_KEY`, a secret of the `channels` environment | The nightly job only: the environment is usable from `main` only. GregoireF/iac writes it from its SOPS files |
| `Config.ChannelsPublicKey`, `build/channels-public-key.pem` | Everyone: it is the public half |

The key exists in the job's memory for one step and is never written to disk or to the log. Replacing it is
described in [Rotate the signing key](../how-to/rotate-the-signing-key.md).

## Why a branch and not `main`

`main` is protected: every change goes through a reviewed pull request and the required checks, with no bypass, not
even for a bot. The nightly job therefore publishes on its own branch, `channels`, which holds nothing but the latest
signed list and its report. Reviewers change the list through `main`; machines only publish it.
