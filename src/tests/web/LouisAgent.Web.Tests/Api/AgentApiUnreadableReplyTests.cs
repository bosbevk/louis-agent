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
    /// through as itself, so a page that stopped waiting isn't told the API failed, and the error's reply is still
    /// let go of.
    /// </summary>
    [Test]
    public async Task ACancellationWhileAnErrorIsRead_ComesThrough_AndTheReplyIsLetGo()
    {
        using var caller = new CancellationTokenSource();
        var body = new BodyThatWaitsForTheCaller(caller.Token);
        var api = new AgentApi(new HttpClient(new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = body }))
        {
            BaseAddress = new Uri("http://localhost/")
        }, new ChatSettings());

        // A streamed message reads only the reply's headers before it looks at the status, so its error's body is read
        // after; the caller stops waiting once that read has begun.
        var reading = Task.Run(async () =>
        {
            await foreach (var _ in api.StreamMessageAsync("a-session", "hello", [], cancellationToken: caller.Token))
            {
            }
        });
        await body.Reading.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await caller.CancelAsync();

        Assert.Multiple(() =>
        {
            Assert.CatchAsync<OperationCanceledException>(() => reading.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.That(body.LetGo, Is.True, "the error's reply was disposed");
        });
    }

    /// <summary>
    /// An error's body that waits for the caller, as a slow body does: it says when its read begins, then waits until
    /// the caller stops waiting, and notes when the reply lets it go. The client reads a body without handing it the
    /// caller's token, so the body is given that token itself.
    /// </summary>
    /// <param name="caller">The token the caller cancels when it stops waiting.</param>
    private sealed class BodyThatWaitsForTheCaller(CancellationToken caller) : HttpContent
    {
        /// <summary>Done once the body's read begins.</summary>
        public TaskCompletionSource Reading { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Whether the reply has let the body go.</summary>
        public bool LetGo { get; private set; }

        /// <summary>Waits until the caller stops waiting, which only a cancellation ends.</summary>
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            Reading.TrySetResult();
            await Task.Delay(Timeout.Infinite, caller);
        }

        /// <summary>No length is known before the read.</summary>
        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        /// <summary>Notes that the reply let it go.</summary>
        protected override void Dispose(bool disposing)
        {
            LetGo = true;
            base.Dispose(disposing);
        }
    }
}
