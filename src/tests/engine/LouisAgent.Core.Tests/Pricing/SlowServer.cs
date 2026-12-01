using System.Net;

namespace LouisAgent.Core.Tests.Pricing;

/// <summary>
/// A server that answers only after a long wait, giving up when the caller does, so a test can hold that a loader
/// stops waiting at its limit and uses its file.
/// </summary>
internal sealed class SlowServer : HttpMessageHandler
{
    /// <summary>How long it takes to answer: far past any limit a test sets.</summary>
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

    /// <summary>Waits, then answers with nothing useful; a cancelled wait ends the call.</summary>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        await Task.Delay(Wait, cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
    }
}
