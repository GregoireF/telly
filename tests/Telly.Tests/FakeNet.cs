using System.Net;
using System.Net.Http;

namespace Telly.Tests;

/// <summary>
/// Answers Telly's HTTP calls from memory, by URL prefix (longest prefix wins). Anything unknown gets a 404.
/// Outside a FakeNet, TestSetup makes every call fail as if offline: no test ever reaches the internet.
/// </summary>
internal sealed class FakeNet : IDisposable
{
    readonly List<(string Prefix, Func<HttpRequestMessage, HttpResponseMessage> Answer)> _routes = [];

    public List<Uri> Calls { get; } = [];

    public FakeNet() => Net.Fake = (request, _) =>
    {
        Calls.Add(request.RequestUri!);
        var url = request.RequestUri!.ToString();
        foreach (var (prefix, answer) in _routes.OrderByDescending(r => r.Prefix.Length))
            if (url.StartsWith(prefix, StringComparison.Ordinal)) return Task.FromResult(answer(request));
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("not found") });
    };

    public FakeNet On(string prefix, string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        _routes.Add((prefix, _ => new HttpResponseMessage(status) { Content = new StringContent(body) }));
        return this;
    }

    public FakeNet On(string prefix, byte[] body)
    {
        _routes.Add((prefix, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }));
        return this;
    }

    public FakeNet Offline(string prefix)
    {
        _routes.Add((prefix, _ => throw new HttpRequestException("offline")));
        return this;
    }

    public void Dispose() => TestSetup.Offline();
}
