using System.Net;
using System.Text;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Web.Replay;
using LouisAgent.Testing.Replay;

namespace LouisAgent.Core.Web.Tests.Replay;

/// <summary>
/// The fetch recorder reads a body only up to the host's page size: a larger one is refused, as the fetcher would
/// refuse it, and nothing of it is saved.
/// </summary>
public class RecordedFetchHandlerTests
{
    private static readonly Uri Page = new("https://example.com/guide");

    /// <summary>A body over the host's page size isn't recorded: the refusal goes on, the folder stays empty.</summary>
    [Test]
    public void ABodyOverTheHostsSize_IsRefused_AndNotRecorded()
    {
        using var folder = new ReplayFolder();
        var page = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(new string('x', 100), Encoding.UTF8, "text/html")
        });
        using var invoker =
            new HttpMessageInvoker(
                new RecordedFetchHandler(folder.Store, new WebLimits { PageBytes = 10 }) { InnerHandler = page });

        using (SessionReplay.Use(new SessionReplay(WebReplayMode.Record, "t", Model: false)))
            Assert.ThrowsAsync<HttpRequestException>(() =>
                invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, Page), CancellationToken.None));

        Assert.That(folder.Entries, Is.Empty);
    }
}
