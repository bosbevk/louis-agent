using LouisAgent.Abstractions.Messages;
using System.Net;
using System.Text;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web.Abstractions.Fetching;
using LouisAgent.Core.Web.Abstractions.Messages;
using LouisAgent.Core.Web.Abstractions.Messages.Holes.Redirects;
using LouisAgent.Core.Web.Abstractions.Messages.Holes.Robots;
using LouisAgent.Core.Web.Fetching;
using LouisAgent.Core.Web.Robots;

namespace LouisAgent.Core.Web.Tests.Fetching;

/// <summary>
/// The fetcher with a robots policy: a disallowed address is refused before anything is sent, on the first request
/// and on every redirect hop, and a page that says no to AI readers is refused once it answers; it follows only the
/// host's redirects and reads only the host's page size.
/// </summary>
public class PageFetcherTests
{
    private const string Closes = "User-agent: *\nDisallow: /private/\n";

    /// <summary>A policy over a fake robots.txt for every site.</summary>
    private static RobotsPolicy PolicyFor(string robots) =>
        new((_, _) => Task.FromResult(new RobotsFile(200, robots)), TimeProvider.System);

    /// <summary>A fetcher on a stub web with a public address for every host, and the policy you give.</summary>
    private static PageFetcher FetcherOn(StubHandler web, RobotsPolicy? robots) =>
        new(new WebLimits(), web, FakeDns.Public, robots: robots);

    /// <summary>A plain 200 page, with an optional header.</summary>
    private static HttpResponseMessage Page(string html, string? header = null, string? value = null)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(html, Encoding.UTF8, "text/html"),
        };
        if (header is not null) response.Headers.Add(header, value);
        return response;
    }

    /// <summary>A disallowed address is refused with the reason, and nothing is sent to the site.</summary>
    [Test]
    public void ADisallowedAddress_IsRefused_BeforeTheRequestIsSent()
    {
        var web = new StubHandler(_ => Page("<p>secret</p>"));
        var fetcher = FetcherOn(web, PolicyFor(Closes));

        var failure = Assert.ThrowsAsync<BlockedAddressException>(() =>
            fetcher.GetFollowingRedirectsAsync(new Uri("https://a.com/private/x")));

        var disallows = new RobotsDisallowsHoles("a.com", "/private/x");
        Assert.That(failure.Message, Is.EqualTo(MessageText.Format(WebToolMessage.RobotsDisallows, disallows)));
        Assert.That(web.Requests, Is.Empty);
    }

    /// <summary>A redirect to a disallowed path is refused at that hop, after the first page was asked for.</summary>
    [Test]
    public void ARedirectToADisallowedPath_IsRefusedAtThatHop()
    {
        var web = new StubHandler(_ =>
        {
            var redirect = new HttpResponseMessage(HttpStatusCode.Found);
            redirect.Headers.Location = new Uri("/private/moved", UriKind.Relative);
            return redirect;
        });
        var fetcher = FetcherOn(web, PolicyFor(Closes));

        var failure = Assert.ThrowsAsync<BlockedAddressException>(() =>
            fetcher.GetFollowingRedirectsAsync(new Uri("https://a.com/recipes/old")));

        Assert.That(failure.Message, Does.Contain("/private/moved"));
        Assert.That(web.Requests, Has.Count.EqualTo(1), "only the first address was requested");
    }

    /// <summary>A page that answers with X-Robots-Tag noai is refused with the signal named.</summary>
    [Test]
    public void AnAnswerWithXRobotsTagNoAi_IsRefused()
    {
        var web = new StubHandler(_ => Page("<p>hello</p>", "X-Robots-Tag", "noindex, noai"));
        var fetcher = FetcherOn(web, PolicyFor(Closes));

        var failure = Assert.ThrowsAsync<BlockedAddressException>(() =>
            fetcher.GetFollowingRedirectsAsync(new Uri("https://a.com/recipes/")));

        var refuses = new PageRefusesAiReadersHoles("a.com", "X-Robots-Tag noai");
        Assert.That(failure.Message, Is.EqualTo(MessageText.Format(WebToolMessage.PageRefusesAiReaders, refuses)));
    }

    /// <summary>A page whose body carries the noai meta is refused too.</summary>
    [Test]
    public void AnAnswerWithTheNoAiMeta_IsRefused()
    {
        var web = new StubHandler(_ => Page("<head><meta name=\"robots\" content=\"noai\"></head><p>hi</p>"));
        var fetcher = FetcherOn(web, PolicyFor(Closes));

        var failure = Assert.ThrowsAsync<BlockedAddressException>(() =>
            fetcher.GetFollowingRedirectsAsync(new Uri("https://a.com/recipes/")));

        var refuses = new PageRefusesAiReadersHoles("a.com", "meta robots noai");
        Assert.That(failure.Message, Is.EqualTo(MessageText.Format(WebToolMessage.PageRefusesAiReaders, refuses)));
    }

    /// <summary>An allowed page is returned, and its body can still be read by whoever asked.</summary>
    [Test]
    public async Task AnAllowedPage_IsReturned_AndItsBodyStillReads()
    {
        var web = new StubHandler(_ => Page("<p>bobotie</p>"));
        var fetcher = FetcherOn(web, PolicyFor(Closes));

        var (response, finalUri) = await fetcher.GetFollowingRedirectsAsync(new Uri("https://a.com/recipes/"));

        Assert.That(finalUri, Is.EqualTo(new Uri("https://a.com/recipes/")));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("<p>bobotie</p>"));
    }

    /// <summary>
    /// With no policy the fetcher behaves as it always did: a closed path and a noai page are both read.
    /// </summary>
    [Test]
    public async Task WithoutAPolicy_NothingChanges()
    {
        var web = new StubHandler(_ => Page("<meta name=\"robots\" content=\"noai\">", "X-Robots-Tag", "noai"));
        var fetcher = FetcherOn(web, null);

        var (response, _) = await fetcher.GetFollowingRedirectsAsync(new Uri("https://a.com/private/x"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(web.Requests, Has.Count.EqualTo(1));
    }

    /// <summary>The fetcher follows as many redirects as the host allows, and says so when there are more.</summary>
    [Test]
    public void TheHostsRedirects_AreAllItFollows()
    {
        var web = new StubHandler(_ =>
        {
            var redirect = new HttpResponseMessage(HttpStatusCode.Found);
            redirect.Headers.Location = new Uri("/next", UriKind.Relative);
            return redirect;
        });
        var fetcher = new PageFetcher(new WebLimits { Redirects = 1 }, web, FakeDns.Public);

        var failure = Assert.ThrowsAsync<HttpRequestException>(() =>
            fetcher.GetFollowingRedirectsAsync(new Uri("https://a.com/old")));

        var tooMany = new FetchTooManyRedirectsHoles(1);
        Assert.That(failure.Message, Is.EqualTo(MessageText.Format(WebToolMessage.FetchTooManyRedirects, tooMany)));
        Assert.That(web.Requests, Has.Count.EqualTo(2), "the page and the one redirect it may follow");
    }

    /// <summary>A page larger than the host allows is refused as too large.</summary>
    [Test]
    public void APageOverTheHostsSize_IsRefused()
    {
        var web = new StubHandler(_ => Page(new string('x', 100)));
        var fetcher = new PageFetcher(new WebLimits { PageBytes = 10 }, web, FakeDns.Public);

        var failure = Assert.ThrowsAsync<HttpRequestException>(() =>
            fetcher.GetFollowingRedirectsAsync(new Uri("https://a.com/big")));

        Assert.That(failure.HttpRequestError, Is.EqualTo(HttpRequestError.ConfigurationLimitExceeded));
    }

    /// <summary>A site that never answers is given up on within the host's wait, not the fetcher's own.</summary>
    [Test]
    public async Task ASiteThatNeverAnswers_IsGivenUpOn_WithinTheHostsWait()
    {
        var fetcher = new PageFetcher(new WebLimits { FetchTimeout = TimeSpan.FromMilliseconds(300) },
            new NeverAnswers(), FakeDns.Public);

        var fetch = fetcher.GetFollowingRedirectsAsync(new Uri("https://a.com/slow"));
        var first = await Task.WhenAny(fetch, Task.Delay(TimeSpan.FromSeconds(5)));

        Assert.That(first, Is.SameAs(fetch));
        Assert.That(() => fetch, Throws.InstanceOf<OperationCanceledException>());
    }

    /// <summary>A site that takes the request and never answers.</summary>
    private sealed class NeverAnswers : HttpMessageHandler
    {
        /// <summary>Waits until the fetcher gives up.</summary>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage();
        }
    }

    /// <summary>The fetcher says the host's page size: 1.5 MB set, today's 5 MB by default.</summary>
    [Test]
    public void TheFetcher_SaysTheHostsLargestPage()
    {
        var limits = new WebLimits { PageBytes = 1_572_864 };

        var sizes = (new PageFetcher(limits).LargestPage.Text, new PageFetcher(new WebLimits()).LargestPage.Text);

        Assert.That(sizes, Is.EqualTo(("1.5 MB", "5 MB")));
    }
}
