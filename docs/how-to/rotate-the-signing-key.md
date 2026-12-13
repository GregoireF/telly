# Rotate the signing key

Use this if the private key of the channel list may have leaked, or to replace it on purpose. The list is signed
with **Ed25519** ([why](../explanation/signed-channel-list.md)); the private key lives in
`%USERPROFILE%\.telly\channels-signing-key.pem` and in the `CHANNELS_SIGNING_KEY` secret of the `channels`
environment, which GregoireF/iac writes from its SOPS files.

Installed copies only trust the public key built into them, so a rotation needs a release: plan it as one.

## Steps

1. **Put the old key aside** (never delete it before the new release is out):

   ```powershell
   Move-Item $env:USERPROFILE\.telly\channels-signing-key.pem $env:USERPROFILE\.telly\channels-signing-key.old.pem
   ```

2. **Create the new pair.** The private key goes to the file, the public key to the console:

   ```powershell
   dotnet run build/sign-channels.cs -- --new-key $env:USERPROFILE\.telly\channels-signing-key.pem
   ```

3. **Put the public key in Telly**: in [`Config.cs`](../../src/Telly.Core/Config.cs) (`ChannelsPublicKey`) and in
   [`build/channels-public-key.pem`](../../build/channels-public-key.pem). A test checks that both are the same.
4. **Release** that version ([how](release.md)).
5. **Once the release is out**, give the private key to the nightly workflow: in GregoireF/iac, replace the
   value of `telly_channels_signing_key` with `sops edit secrets/github.sops.yaml`, in a pull request. Its apply
   writes the secret; the diff shows the key changed, never its value.

6. Run the `channels` workflow by hand (**Actions › channels › Run workflow**) and check that the new list is accepted:
   on a PC with the new version, the journal says « nouvelle liste des chaînes vérifiée ».

Between steps 4 and 5, copies that have not updated yet keep their last verified list: nothing breaks, the channel
list just stops changing for them until they update.

## Check a key without showing it

```powershell
dotnet run build/sign-channels.cs -- --public-key $env:USERPROFILE\.telly\channels-signing-key.pem
```

prints the public half; it must match `build/channels-public-key.pem`.
