using LouisAgent.Abstractions.Measures;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Abstractions.Web.Fetching;
using LouisAgent.Abstractions.Web.Rendering;
using LouisAgent.Abstractions.Web.Search;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Web.Abstractions.Fetching;
using LouisAgent.Core.Web.Abstractions.Messages;
using LouisAgent.Core.Web.Abstractions.Rendering;
using LouisAgent.Core.Web.Abstractions.Search;

namespace LouisAgent.Core.Web;

/// <summary>
/// The web on a host with no web library: no browser, and a search provider, a renderer and a fetcher that each say
/// web access isn't set up, so a web tool answers the model with why instead of failing.
/// </summary>
/// <remarks>
/// Null Object: the engine factory holds one of these when a host hands it no web access and asks it the same
/// questions, so no toolset has an "if there is a web" branch. It is given the host's web limits, so the fetcher it
/// hands out states the host's page size, as a real one would.
/// </remarks>
/// <param name="limits">The host's web limits.</param>
public sealed class NoWebAccess(WebLimits limits) : IWebAccess
{
    private static readonly string Reason = MessageText.Format(WebToolMessage.WebAccessNotSetUp);

    /// <summary>A search that answers with the reason.</summary>
    public IWebSearchProvider Search { get; } = new UnavailableSearchProvider("none", Reason);

    /// <summary>No browser, so a toolset that needs one is unavailable.</summary>
    public IWebBrowser? Browser => null;

    /// <summary>A renderer that fails every page with the reason.</summary>
    public IPageRenderer Renderer { get; } = new UnavailablePageRenderer(Reason);

    /// <summary>A fetcher that fails every fetch with the reason, stating the host's page size.</summary>
    public IPageFetcher NewFetcher() => new UnavailablePageFetcher(Reason, new ByteSize(limits.PageBytes));

    /// <summary>Nothing named, nothing ready.</summary>
    public WebSetup Setup => WebSetup.None;
}
