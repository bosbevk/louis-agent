using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Abstractions.Web.Search;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Web.Abstractions.Choices;
using LouisAgent.Core.Web.Browsing;
using LouisAgent.Core.Web.Browsing.Chrome;
using LouisAgent.Core.Web.Replay;

namespace LouisAgent.Core.Web.Tests;

/// <summary>
/// The web as the library gives it to the engine: the browser BROWSER_URL names, with the user agent the settings
/// say, none without a usable address; the renderer and the browser read through the same Chrome; a search provider
/// of the host's own is recorded only where a store is kept; every fetcher keeps to the host's web limits.
/// </summary>
public class WebAccessTests
{
    /// <summary>A search provider of the host's own that finds nothing.</summary>
    private sealed class NoSearch : IWebSearchProvider
    {
        /// <summary>What the tools call it.</summary>
        public string Name => "none";

        /// <summary>Finds nothing.</summary>
        public Task<IReadOnlyList<WebSearchResult>> SearchAsync(WebSearchQuery query,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<WebSearchResult>>([]);
    }

    /// <summary>A browser of the test's own that visits nothing and answers with an empty page.</summary>
    private sealed class FakeBrowser : IWebBrowser
    {
        /// <summary>An empty page at the address asked for.</summary>
        public Task<BrowserVisit> VisitAsync(Uri url, Func<Uri, bool>? capture = null, BrowserSession? session = null,
            string? script = null, string? readySelector = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new BrowserVisit(url.ToString(), "", []));
    }

    /// <summary>A session's context over the web these settings name, with a search that finds nothing.</summary>
    private static ToolsetContext Context(AgentOptions options)
    {
        var limits = new EngineLimits();
        return new ToolsetContext(options, WebAccess.Create(options, null, new NoSearch(), limits.Web), limits);
    }

    /// <summary>
    /// The setup names the search provider and renderer the settings pick, by wire name, and whether each is ready.
    /// </summary>
    [Test]
    public void TheSetup_NamesWhatTheSettingsPick()
    {
        var named = new AgentOptions
        {
            WebSearchProvider = WebSearchProviderKind.Tavily,
            PageRenderer = PageRendererKind.Chrome
        };

        Assert.That(WebAccess.Create(named, null, new WebLimits()).Setup,
            Is.EqualTo(new WebSetup("tavily", false, "chrome", false)), "named, but without a key or a browser");
    }

    /// <summary>The browser the engine gets is the Chrome BROWSER_URL names, behind the robots policy.</summary>
    [Test]
    public void BrowserUrl_GivesTheChromeItNames_UnderTheRobotsPolicy() =>
        Assert.That(Context(new AgentOptions { BrowserUrl = "http://puls-browser:9222" }).Browser,
            Is.TypeOf<RobotsWebBrowser>());

    /// <summary>No usable address is no browser.</summary>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("not a url")]
    public void WithoutAUsableBrowserUrl_ThereIsNoBrowser(string? url) =>
        Assert.That(Context(new AgentOptions { BrowserUrl = url }).Browser, Is.Null);

    /// <summary>The user agent goes from the setting to the browser; unset, the browser keeps Chrome's own.</summary>
    [Test]
    public void TheChromeItNames_SaysWhatTheOptionsSay_ToEverySite()
    {
        var limits = new WebLimits();
        var namedOptions = new AgentOptions
        {
            BrowserUrl = "http://browser:9222",
            BrowserUserAgent = "Puls/1.0 (+https://example.test)"
        };
        var named = WebBrowserFactory.Create(namedOptions, limits);
        var plain = WebBrowserFactory.Create(new AgentOptions { BrowserUrl = "http://browser:9222" }, limits);

        Assert.That(((ChromeWebBrowser)named!).UserAgent, Is.EqualTo("Puls/1.0 (+https://example.test)"));
        Assert.That(((ChromeWebBrowser)plain!).UserAgent, Is.Null);
    }

    /// <summary>A test's own browser, given as a part, is the one the tools get.</summary>
    [Test]
    public void TheBrowserGiven_IsTheOneUsed()
    {
        var fake = new FakeBrowser();

        var context = new ToolsetContext(new AgentOptions(),
            new WebParts(new NoSearch(), new WebLimits(), Browser: fake),
            new EngineLimits());

        Assert.That(context.Browser, Is.SameAs(fake));
    }

    /// <summary>
    /// The host's web limits reach every fetcher it hands out, and the browser: here, the page size and the page cap.
    /// </summary>
    [Test]
    public void TheHostsWebLimits_ReachItsFetchers_AndItsBrowser()
    {
        var limits = new WebLimits
        {
            PageBytes = 1_572_864,
            BrowserPages = 2
        };
        var options = new AgentOptions { BrowserUrl = "http://puls-browser:9222" };

        var web = WebAccess.Create(options, null, limits);

        var chrome = (ChromeWebBrowser)((RobotsWebBrowser)web.Browser!).Inner;
        Assert.That((web.NewFetcher().LargestPage.Text, chrome.Pages), Is.EqualTo(("1.5 MB", PageGate.For(2))));
    }

    /// <summary>A provider given by a host records like a real one, so a test can prove a replay with one.</summary>
    [Test]
    public void AHostsOwnSearchProvider_IsRecordedOnlyWhereAStoreIsKept()
    {
        var own = new NoSearch();
        string folder = Path.Combine(Path.GetTempPath(), $"louis-replay-{Guid.NewGuid():N}");

        var limits = new WebLimits();
        var recorded = WebAccess.Create(new AgentOptions(), new ReplayStore(folder), own, limits).Search;
        var plain = WebAccess.Create(new AgentOptions(), null, own, limits).Search;

        Assert.That(recorded, Is.TypeOf<RecordedSearchProvider>());
        Assert.That(plain, Is.SameAs(own));
    }
}
