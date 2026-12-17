# Release a version

Use this to publish a new version of Telly. Installed copies find it by themselves within six hours and install it
silently when Telly closes ([ADR 0002](../adr/0002-velopack-and-github-releases.md)).

```mermaid
flowchart LR
    tag["git tag v1.1.0<br>git push --tags"] --> build["release · build<br>(read-only token)"]
    build --> tests["tests + 80 % coverage gate"]
    tests --> pack["Velopack pack<br>with deltas from the previous release"]
    pack --> install["real install / uninstall test"]
    install --> sums["SHA256SUMS + build provenance<br>(GitHub attestation)"]
    sums --> approve{{"release environment:<br>a maintainer approves"}}
    approve --> publish["release · publish<br>GitHub Release"]
    publish --> pcs["installed copies:<br>download, install on close"]
```

## Steps

1. Make sure `main` is green (the `ci passed` check) and the version in
   [`Telly.App.csproj`](../../src/Telly.App/Telly.App.csproj) is the one you want to publish (`<Version>`).
   In [`CHANGELOG.md`](../../CHANGELOG.md), the `[Unreleased]` entries move under the new version and its date.
2. Tag it and push the tag:

   ```powershell
   git tag -s v1.1.0 -m "Telly 1.1.0"
   git push origin v1.1.0
   ```

3. In the **Actions** tab, the `release` workflow builds, tests and packs. When the `build` job is done, the
   `publish` job waits for the **release** environment: review the run, then **Approve and deploy**.
4. The GitHub Release appears with `Telly-win-Setup.exe`, the portable zip, the Velopack packages and `SHA256SUMS`.

## Check it

```powershell
gh release view v1.1.0 -R GregoireF/telly
gh attestation verify Telly-win-Setup.exe -R GregoireF/telly
```

On a PC with Telly installed, the next start after the update shows the toast « Telly a été mis à jour ».

## Locally

[`build/pack.ps1`](../../build/pack.ps1) packs a version on your PC into `releases/`, and
[`build/installer-test.ps1`](../../build/installer-test.ps1) installs it, uninstalls it keeping the channels,
reinstalls it, then uninstalls it erasing everything, and checks that nothing is left.
