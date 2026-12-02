using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Pricing;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Abstractions.Web.Fetching;
using LouisAgent.Abstractions.Web.Rendering;
using LouisAgent.Abstractions.Web.Search;

namespace LouisAgent.Packs.Site.Tests;

/// <summary>
/// A host that offers the site pack nothing: no site, and no web, which the pack never asks for. Building its tools
/// needs only the site's places, which fall back to none.
/// </summary>
internal sealed class NoPackContext : IPackContext
{
    /// <summary>Never asked by the site pack.</summary>
    public string WorkspaceRoot => throw new NotSupportedException();

    /// <summary>No browser.</summary>
    public IWebBrowser? Browser => null;

    /// <summary>Never asked by the site pack.</summary>
    public IWebSearchProvider WebSearch => throw new NotSupportedException();

    /// <summary>Never asked by the site pack.</summary>
    public IPageRenderer Renderer => throw new NotSupportedException();

    /// <summary>No rates.</summary>
    public ICurrencyRates? CurrencyRates => null;

    /// <summary>Never asked by the site pack.</summary>
    public ScriptInterpreters Scripts => throw new NotSupportedException();

    /// <summary>Never asked by the site pack.</summary>
    public IPageFetcher NewFetcher() => throw new NotSupportedException();
}
