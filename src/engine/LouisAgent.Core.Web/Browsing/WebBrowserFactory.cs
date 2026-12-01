using LouisAgent.Composition.Web.Browsing;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web.Replay;
using LouisAgent.Core.Web.Robots;
using LouisAgent.Core.Sessions.Replay.Store;

namespace LouisAgent.Core.Web.Browsing;

/// <summary>
/// Builds the process's guarded browser from configuration: none without a usable <c>BROWSER_URL</c>; otherwise the
/// headless Chrome with the user agent <c>BROWSER_USER_AGENT</c> names and the host's page cap and waits, wrapped in a
/// recording browser when the process's <see cref="ReplayStore"/> is passed (the store reads its folder from the
/// settings, not this factory). Built once and handed to everything that reads a page (the shops and the page
/// renderer), so they share one browser and one store; it sits beside the browser as the renderer's and the search
/// provider's factories sit by theirs.
/// </summary>
public static class WebBrowserFactory
{
    /// <summary>
    /// The process's browser, or none without a BROWSER_URL: Chrome, recorded when there is a store, and, when there is
    /// a robots policy, outside both, so a page robots.txt closes never reaches the recording or Chrome (ADR 0068).
    /// </summary>
    /// <param name="options">Where Chrome answers, and what it tells sites it is.</param>
    /// <param name="replay">The process's store of recorded visits; none records nothing.</param>
    /// <param name="robots">The policy every page is asked against first; none asks nothing.</param>
    /// <param name="limits">The host's page cap and waits; today's when none are given.</param>
    public static IWebBrowser? Create(AgentOptions options, ReplayStore? replay = null, RobotsPolicy? robots = null,
        WebLimits? limits = null)
    {
        if (!Uri.TryCreate(options.BrowserUrl?.Trim(), UriKind.Absolute, out var url)) return null;
        var chrome = new ChromeWebBrowser(url, userAgent: options.BrowserUserAgent, limits: limits);
        IWebBrowser browser = replay is null ? chrome : new RecordedWebBrowser(chrome, replay);
        return robots is null ? browser : new RobotsWebBrowser(browser, robots);
    }
}
