using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web.Replay;
using LouisAgent.Core.Web.Robots;
using LouisAgent.Core.Sessions.Replay.Store;

namespace LouisAgent.Core.Web.Browsing;

/// <summary>
/// Builds the process's guarded browser from its settings, once, and hands it to everything that reads a page, so
/// they share one browser and one store. Without a usable <c>Agent:BrowserUrl</c> there is none.
/// </summary>
public static class WebBrowserFactory
{
    /// <summary>
    /// The process's browser: Chrome, recorded when there is a store, and the robots policy outside both, so a page
    /// robots.txt closes never reaches the recording or Chrome (ADR 0068).
    /// </summary>
    /// <param name="options">Where Chrome answers, and what it tells sites it is.</param>
    /// <param name="limits">The host's web limits: the page cap and the waits.</param>
    /// <param name="replay">The process's store of recorded visits; none records nothing.</param>
    /// <param name="robots">The policy every page is asked against first; none asks nothing.</param>
    public static IWebBrowser? Create(AgentOptions options, WebLimits limits, ReplayStore? replay = null,
        RobotsPolicy? robots = null)
    {
        if (!Uri.TryCreate(options.BrowserUrl?.Trim(), UriKind.Absolute, out var url)) return null;
        var chrome = new ChromeWebBrowser(url, limits, userAgent: options.BrowserUserAgent);
        IWebBrowser browser = replay is null ? chrome : new RecordedWebBrowser(chrome, replay);
        return robots is null ? browser : new RobotsWebBrowser(browser, robots);
    }
}
