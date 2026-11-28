using System.Net.Http;

namespace Telly;

/// <summary>
/// Every HTTP call of Telly goes through one shared handler (one connection pool for the whole app).
/// Tests plug a fake answer in <see cref="Fake"/>, so the network code is exercised without the internet.
/// </summary>
internal static class Net
{
    /// <summary>Test hook: when set, answers every request instead of the network.</summary>
    internal static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? Fake { get; set; }

    static readonly HttpMessageHandler Shared = new Switch(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(10) });

    /// <summary>
    /// Telly's one honest identity, sent by every request and given to VLC for every stream. It must stay the same
    /// everywhere: TF1 ties a stream's token to the client that asked for it, and refuses one that says "LibVLC".
    /// </summary>
    public const string UserAgent = "Telly/1.0 (+https://github.com/GregoireF/telly)";

    /// <summary>An HTTP client with Telly's identity (<see cref="UserAgent"/>).</summary>
    public static HttpClient Client(TimeSpan timeout)
    {
        var c = new HttpClient(Shared, disposeHandler: false) { Timeout = timeout };
        c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return c;
    }

    sealed class Switch(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Fake is { } fake ? fake(request, cancellationToken) : base.SendAsync(request, cancellationToken);
    }
}
