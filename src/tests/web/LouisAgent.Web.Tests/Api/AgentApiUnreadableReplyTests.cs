using System.Net;
using System.Text;
using LouisAgent.Api.Contracts.Admin;
using LouisAgent.Api.Contracts.Admin.Screens;
using LouisAgent.Web.Api;
using LouisAgent.Web.Storage;

namespace LouisAgent.Web.Tests.Api;

/// <summary>
/// A reply that isn't JSON, such as a web page from a dev server or a proxy, is an API error a page can show, not a
/// crash that takes the whole app down with it. Every page already catches an API error.
/// </summary>
public class AgentApiUnreadableReplyTests
{
    /// <summary>The API client over a server that answers everything with a web page.</summary>
    private static AgentApi OverAWebPage() => new(new HttpClient(new StubHandler(_ =>
        new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<!DOCTYPE html><html></html>", Encoding.UTF8, "text/html")
        }))
    {
        BaseAddress = new Uri("http://localhost/")
    }, new ChatSettings());

    /// <summary>On the admin's wire, it says the reply couldn't be read.</summary>
    [Test]
    public void AWebPage_OnTheAdminsWire_IsAnApiError()
    {
        var error = Assert.ThrowsAsync<AgentApiException>(() =>
            OverAWebPage().GetAsync<ScreensReply>("v1/admin/screens", AdminJson.SnakeCase));

        Assert.That(error!.Message, Does.Contain("couldn't be read"));
    }

    /// <summary>On a site's own routes, the same.</summary>
    [Test]
    public void AWebPage_OnASitesRoute_IsAnApiError() =>
        Assert.ThrowsAsync<AgentApiException>(() => OverAWebPage().GetAsync<ScreensReply>("v1/anything"));

    /// <summary>
    /// A cancellation while an error's body is read is the caller's cancellation, never an API error: it comes
    /// through as itself, so a page that stopped waiting isn't told the API failed (FX284).
    /// </summary>
    [Test]
    public void ACancellationWhileAnErrorIsRead_ComesThrough_NotAsAnApiError()
    {
        var api = new AgentApi(new HttpClient(new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new CancelledWhileRead() }))
        {
            BaseAddress = new Uri("http://localhost/")
        }, new ChatSettings());

        // A streamed message reads only the reply's headers before it looks at the status, so its error's body is read
        // after, where the cancellation comes.
        Assert.CatchAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in api.StreamMessageAsync("a-session", "hello", []))
            {
            }
        });
    }

    /// <summary>A body whose read is cancelled, as one is when the caller stops waiting.</summary>
    private sealed class CancelledWhileRead : HttpContent
    {
        /// <summary>The read is cancelled as it starts.</summary>
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            throw new OperationCanceledException();

        /// <summary>No length is known before the read.</summary>
        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
