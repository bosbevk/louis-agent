using LouisAgent.Choices;
using LouisAgent.Composition.Web.Browsing;
using LouisAgent.Composition.Web.Fetching;
using LouisAgent.Composition.Web.Rendering;
using LouisAgent.Composition.Web.Search;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Web.Browsing;
using LouisAgent.Core.Web.Fetching;
using LouisAgent.Core.Web.Rendering;
using LouisAgent.Core.Web.Replay;
using LouisAgent.Core.Web.Robots;
using LouisAgent.Core.Web.Search;

namespace LouisAgent.Core.Web;

/// <summary>
/// The web as this library gives it to the engine: one robots.txt policy for the process, one guarded browser from
/// <c>BROWSER_URL</c> if there is one, the search provider the settings name, wrapped by the recorder where a replay
/// store is kept, the page renderer the settings pick, reading through the browser, and a fetcher per call under the
/// policy and the store. Each keeps to the host's web limits: the page size, the redirects, the browser's page cap and
/// its waits. A host hands <see cref="Create(AgentOptions, ReplayStore?, WebLimits)"/> to <c>AgentHost.Build</c> in
/// its <c>HostServices</c>.
/// </summary>
/// <remarks>
/// The real side of core's <see cref="IWebAccess"/> seam (Separated Interface), so core ships no browser binary.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0068-every-fetch-obeys-robots-txt.md">ADR 0068: every fetch obeys robots.txt</seealso>
public sealed class WebAccess : IWebAccess
{
    private readonly AgentOptions _options;
    private readonly ReplayStore? _replay;
    private readonly RobotsPolicy _robots;
    private readonly WebLimits _limits;

    private WebAccess(AgentOptions options, ReplayStore? replay, IWebSearchProvider search, WebLimits limits)
    {
        _options = options;
        _replay = replay;
        _limits = limits;
        // The policy reads robots.txt through a fetcher of its own that has no policy.
        _robots = new RobotsPolicy(RobotsFileFetch.Through(new PageFetcher(replay: replay, limits: limits)));
        Search = RecordedSearchProvider.Around(search, replay);
        Browser = WebBrowserFactory.Create(options, replay, _robots, limits);
    }

    /// <summary>
    /// The web from the settings, the store and the host's web limits, the search provider the settings name.
    /// </summary>
    public static IWebAccess Create(AgentOptions options, ReplayStore? replay, WebLimits limits) =>
        new WebAccess(options, replay, WebSearchProviderFactory.Create(options), limits);

    /// <summary>The same, with today's web limits.</summary>
    public static IWebAccess Create(AgentOptions options, ReplayStore? replay = null) =>
        Create(options, replay, new WebLimits());

    /// <summary>
    /// The same, with a search provider of the host's own (a test's fake, recorded like a real one), and today's web
    /// limits when none are given.
    /// </summary>
    public static IWebAccess Create(AgentOptions options, ReplayStore? replay, IWebSearchProvider search,
        WebLimits? limits = null) =>
        new WebAccess(options, replay, search, limits ?? new WebLimits());

    /// <summary>The provider the settings name, recorded where a store is kept.</summary>
    public IWebSearchProvider Search { get; }

    /// <summary>The one guarded browser from <c>BROWSER_URL</c>; none without Chrome.</summary>
    public IWebBrowser? Browser { get; }

    /// <summary>The renderer the settings pick, made for each ask as before, over the one browser.</summary>
    public IPageRenderer Renderer => PageRendererFactory.Create(_options, browser: Browser);

    /// <summary>A fetcher for one call, under the process's robots policy, its store and the host's limits.</summary>
    public IPageFetcher NewFetcher() => new PageFetcher(replay: _replay, robots: _robots, limits: _limits);

    /// <summary>The search provider and renderer the settings pick, by wire name, and whether each is set up.</summary>
    public WebSetup Setup => new(WebSearchProviderFactory.Resolve(_options)?.Wire(),
        WebSearchProviderFactory.IsReady(_options), PageRendererFactory.Resolve(_options)?.Wire(),
        PageRendererFactory.IsReady(_options));
}
