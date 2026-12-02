using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Abstractions.Web.Fetching;
using LouisAgent.Abstractions.Web.Rendering;
using LouisAgent.Abstractions.Web.Search;
using LouisAgent.Core.Config.Limits;

namespace LouisAgent.Core.Web;

/// <summary>
/// Web access from the parts given, for a test or a host that brings its own: the search provider, a browser if
/// any, a renderer, a way to make a fetcher. What isn't given is <see cref="NoWebAccess"/>'s, which says web access
/// isn't set up and keeps to the host's web limits.
/// </summary>
/// <param name="Search">The search provider the tools get.</param>
/// <param name="Limits">The host's web limits, which the "not set up" parts keep to.</param>
/// <param name="Browser">The browser, if any.</param>
/// <param name="Renderer">The page renderer; none means the "not set up" one.</param>
/// <param name="Fetcher">How a fetcher is made for a call; none means the "not set up" one.</param>
/// <param name="Setup">What the parts are, by name; none names nothing.</param>
public sealed record WebParts(
    IWebSearchProvider Search,
    WebLimits Limits,
    IWebBrowser? Browser = null,
    IPageRenderer? Renderer = null,
    Func<IPageFetcher>? Fetcher = null,
    WebSetup? Setup = null) : IWebAccess
{
    /// <summary>What the parts are, by name; nothing named when none was given.</summary>
    WebSetup IWebAccess.Setup => Setup ?? WebSetup.None;

    /// <summary>The renderer given, else the one that says web access isn't set up.</summary>
    IPageRenderer IWebAccess.Renderer => Renderer ?? new NoWebAccess(Limits).Renderer;

    /// <summary>A fetcher the way given, else one that says web access isn't set up.</summary>
    public IPageFetcher NewFetcher() => Fetcher?.Invoke() ?? new NoWebAccess(Limits).NewFetcher();
}
