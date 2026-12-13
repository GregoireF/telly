#:package NSec.Cryptography@26.4.0
#:property PublishAot=false
// Signs the channel list with Ed25519 (NSec, on libsodium): writes <list>.sig, the 64-byte signature in base64.
// Telly accepts a downloaded list only if this signature matches the public key built into it
// (Config.ChannelsPublicKey, also in build/channels-public-key.pem).
//
//   dotnet run build/sign-channels.cs -- channels/channels.json [private-key.pem]
//
// The private key (PKCS#8 PEM) comes from $CHANNELS_SIGNING_KEY (the nightly workflow gets it from the
// channels environment), else from the file given, else from %USERPROFILE%\.telly\channels-signing-key.pem.
//
//   dotnet run build/sign-channels.cs -- --new-key <private-key.pem>
//
// creates a new key pair: the private key in that file (never commit it), the public key on the console.
//
//   dotnet run build/sign-channels.cs -- --public-key <private-key.pem>
//
// prints the public key of an existing private key.
using System.Text;
using NSec.Cryptography;

var ed25519 = SignatureAlgorithm.Ed25519;

if (args is ["--new-key", var newKeyFile])
{
    if (File.Exists(newKeyFile)) { Console.Error.WriteLine($"{newKeyFile} exists: move it away first."); return 1; }
    using var created = Key.Create(ed25519, new KeyCreationParameters { ExportPolicy = KeyExportPolicies.AllowPlaintextExport });
    File.WriteAllBytes(newKeyFile, created.Export(KeyBlobFormat.PkixPrivateKeyText));
    Console.WriteLine(Encoding.ASCII.GetString(created.PublicKey.Export(KeyBlobFormat.PkixPublicKeyText)).Trim());
    return 0;
}

if (args is ["--public-key", var privateFile])
{
    using var k = Key.Import(ed25519, File.ReadAllBytes(privateFile), KeyBlobFormat.PkixPrivateKeyText);
    Console.WriteLine(Encoding.ASCII.GetString(k.PublicKey.Export(KeyBlobFormat.PkixPublicKeyText)).Trim());
    return 0;
}

if (args.Length is < 1 or > 2) { Console.Error.WriteLine("usage: sign-channels.cs <channels.json> [private-key.pem] | --new-key <file>"); return 2; }
var list = args[0];
var keyFile = args.Length == 2 ? args[1]
    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".telly", "channels-signing-key.pem");
var pem = Environment.GetEnvironmentVariable("CHANNELS_SIGNING_KEY") is { Length: > 0 } fromEnv ? fromEnv
    : File.Exists(keyFile) ? File.ReadAllText(keyFile) : null;
if (pem is null) { Console.Error.WriteLine("No signing key: the list is NOT signed (Telly will ignore it)."); return 3; }

using var key = Key.Import(ed25519, Encoding.ASCII.GetBytes(pem.Trim()), KeyBlobFormat.PkixPrivateKeyText);
var data = File.ReadAllBytes(list);
var signature = ed25519.Sign(key, data);
if (!ed25519.Verify(key.PublicKey, data, signature)) { Console.Error.WriteLine("Signature does not verify."); return 4; }
File.WriteAllText(list + ".sig", Convert.ToBase64String(signature));
Console.WriteLine($"{Path.GetFileName(list)} signed (Ed25519)");
return 0;
