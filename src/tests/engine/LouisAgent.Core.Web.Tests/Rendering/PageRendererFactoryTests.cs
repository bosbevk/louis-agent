using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web.Abstractions.Choices;
using LouisAgent.Core.Web.Abstractions.Rendering;
using LouisAgent.Core.Web.Rendering;
using LouisAgent.Core.Web.Rendering.Providers;

namespace LouisAgent.Core.Web.Tests.Rendering;

/// <summary>
/// Which page renderer the settings pick: the one named, or else our own Chrome if we know where it runs, or else
/// Tavily's. One that can't work tells the model what to set the first time it's used.
/// </summary>
public class PageRendererFactoryTests
{
    /// <summary>The address of the browser these tests pretend to have.</summary>
    private const string Browser = "http://puls-browser:9222";

    /// <summary>Core's settings with this renderer named, this browser and this Tavily key.</summary>
    private static AgentOptions Options(PageRendererKind? renderer, string? browserUrl, string? tavilyKey = null) =>
        new()
        {
            PageRenderer = renderer,
            BrowserUrl = browserUrl,
            TavilyApiKey = tavilyKey
        };

    /// <summary>
    /// The renderer follows the settings: the one named, otherwise Chrome if we know where it runs, otherwise Tavily.
    /// One that can't work is the "not set up" renderer.
    /// </summary>
    [TestCase(null, Browser, null, typeof(ChromePageRenderer))]
    [TestCase(null, Browser, "tvly-key", typeof(ChromePageRenderer))]
    [TestCase(null, null, "tvly-key", typeof(TavilyPageRenderer))]
    [TestCase(null, null, null, typeof(UnavailablePageRenderer))]
    [TestCase(PageRendererKind.Chrome, Browser, "tvly-key", typeof(ChromePageRenderer))]
    [TestCase(PageRendererKind.Chrome, null, "tvly-key", typeof(UnavailablePageRenderer))]
    [TestCase(PageRendererKind.Tavily, Browser, "tvly-key", typeof(TavilyPageRenderer))]
    [TestCase(PageRendererKind.Tavily, Browser, null, typeof(UnavailablePageRenderer))]
    public void TheRenderer_IsPickedFromConfiguration(PageRendererKind? renderer, string? browserUrl,
        string? tavilyKey, Type expected) =>
        Assert.That(PageRendererFactory.Create(Options(renderer, browserUrl, tavilyKey), new WebLimits()),
            Is.TypeOf(expected));

    /// <summary>Names the renderer <c>Create</c> would build, or nothing when none is set up.</summary>
    [TestCase(null, Browser, "tvly-key", PageRendererKind.Chrome)]
    [TestCase(null, null, "tvly-key", PageRendererKind.Tavily)]
    [TestCase(null, null, null, null)]
    [TestCase(PageRendererKind.Tavily, Browser, null, PageRendererKind.Tavily)]
    public void Resolve_NamesTheRendererThatCreateWouldPick(PageRendererKind? renderer, string? browserUrl,
        string? tavilyKey, PageRendererKind? expected) =>
        Assert.That(PageRendererFactory.Resolve(Options(renderer, browserUrl, tavilyKey)), Is.EqualTo(expected));

    /// <summary>
    /// Says whether the renderer you'd get is set up, and <c>Create</c> agrees: you get the "not set up" renderer
    /// exactly when this says no.
    /// </summary>
    [TestCase(PageRendererKind.Chrome, Browser, null, true)]
    [TestCase(PageRendererKind.Chrome, null, "tvly-key", false)]
    [TestCase(PageRendererKind.Tavily, null, "tvly-key", true)]
    [TestCase(PageRendererKind.Tavily, Browser, null, false)]
    [TestCase(null, Browser, null, true)]
    [TestCase(null, null, "tvly-key", true)]
    [TestCase(null, null, null, false)]
    public void IsReady_SaysWhetherTheSelectedRendererCanWork_AndCreateAgrees(PageRendererKind? renderer,
        string? browserUrl, string? tavilyKey, bool expected)
    {
        var options = Options(renderer, browserUrl, tavilyKey);

        Assert.Multiple(() =>
        {
            Assert.That(PageRendererFactory.IsReady(options), Is.EqualTo(expected));
            Assert.That(PageRendererFactory.Create(options, new WebLimits()) is UnavailablePageRenderer,
                Is.EqualTo(!expected));
        });
    }

    /// <summary>Chrome reads through the browser it is handed, so a recorded run holds every page.</summary>
    [TestCase(null)]
    [TestCase(PageRendererKind.Chrome)]
    public async Task TheBrowserGiven_IsTheOneTheChromeRendererReadsThrough(PageRendererKind? renderer)
    {
        // The process builds one browser and hands it in, so Chrome's reads are recorded along with the shops'.
        var browser = new CountingBrowser();

        var made = PageRendererFactory.Create(Options(renderer, Browser), new WebLimits(), browser: browser);
        await made.RenderAsync(new Uri("https://example.com/recipe"));

        Assert.That((made.GetType(), browser.Calls), Is.EqualTo((typeof(ChromePageRenderer), 1)));
    }

    /// <summary>Handing over a browser doesn't make Chrome available when we don't know where Chrome runs.</summary>
    [Test]
    public void ABrowserGiven_NeverMakesChromeAvailableWhereBrowserUrlIsNotSet() =>
        Assert.That(
            PageRendererFactory.Create(Options(PageRendererKind.Chrome, null), new WebLimits(),
                browser: new CountingBrowser()),
            Is.TypeOf<UnavailablePageRenderer>());

    /// <summary>Chrome with no browser address gives a renderer that says to set <c>Agent:BrowserUrl</c>.</summary>
    [Test]
    public void ChromeWithoutABrowser_SaysToSetBrowserUrl() =>
        Assert.That(
            () => PageRendererFactory.Create(Options(PageRendererKind.Chrome, null), new WebLimits())
                .RenderAsync(new Uri("https://www.pnp.co.za/")),
            Throws.TypeOf<PageRenderException>().With.Message.Contains("Agent:BrowserUrl"));

    /// <summary>A fake browser that counts how often it is asked to visit a page.</summary>
    private sealed class CountingBrowser : IWebBrowser
    {
        /// <summary>How many pages it has been asked to visit.</summary>
        public int Calls { get; private set; }

        /// <summary>Pretends to visit the page, and counts the visit.</summary>
        public Task<BrowserVisit> VisitAsync(Uri url, Func<Uri, bool>? capture = null, BrowserSession? session = null,
            string? script = null, string? readySelector = null, CancellationToken cancellationToken = default)
        {
            Calls++;

            // A page that renders to a little HTML, so the renderer has something to read.
            return Task.FromResult(new BrowserVisit(url.ToString(), "<html><body>hello</body></html>", []));
        }
    }
}
