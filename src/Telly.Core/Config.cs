namespace Telly;

/// <summary>Release wiring: updates (GitHub Releases, Velopack) and the signed daily channel list.</summary>
public static class Config
{
    /// <summary>Public GitHub repository, e.g. "https://github.com/owner/telly". Empty = no updates, no remote list.</summary>
    public const string GitHubRepo = "https://github.com/GregoireF/telly";

    /// <summary>Raw URL of the daily channel list (+ ".sig"), published on the <c>channels</c> branch by the nightly workflow.</summary>
    public static string? ChannelsUrl => GitHubRepo.Length == 0 ? null
        : GitHubRepo.Replace("https://github.com/", "https://raw.githubusercontent.com/") + "/channels/channels.json";

    /// <summary>
    /// Public half of the key that signs channels.json (Ed25519, verified with NSec / libsodium; build/sign-channels.cs signs). The private half lives outside the
    /// repository (%USERPROFILE%\.telly\channels-signing-key.pem) and in the CHANNELS_SIGNING_KEY secret of the channels environment, read by the nightly workflow only.
    /// </summary>
    public const string ChannelsPublicKey = """
        -----BEGIN PUBLIC KEY-----
        MCowBQYDK2VwAyEA1iGRIatA/Bquj3JnZJyKDxJSyILh5aT1Fqt7p12DhC4=
        -----END PUBLIC KEY-----
        """;
}
