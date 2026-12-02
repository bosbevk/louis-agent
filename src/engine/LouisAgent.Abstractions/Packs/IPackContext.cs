using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Abstractions.Pricing;
using LouisAgent.Abstractions.Sites;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Abstractions.Web.Fetching;
using LouisAgent.Abstractions.Web.Rendering;
using LouisAgent.Abstractions.Web.Search;

namespace LouisAgent.Abstractions.Packs;

/// <summary>
/// What the running agent offers a pack's tools when it builds them. The engine implements it, and a pack sees only
/// this.
/// </summary>
/// <remarks>
/// Separated Interface (Fowler, PoEAA): the contract sits apart from what implements it, so a pack needs this small
/// package and not the whole engine.
/// </remarks>
public interface IPackContext
{
    /// <summary>The folder the agent works in. A tool that touches files stays inside it.</summary>
    string WorkspaceRoot { get; }

    /// <summary>The headless browser, when this instance has one.</summary>
    IWebBrowser? Browser { get; }

    /// <summary>The web search this instance uses.</summary>
    IWebSearchProvider WebSearch { get; }

    /// <summary>What reads a page a browser has to draw; one that says so when this instance has none.</summary>
    IPageRenderer Renderer { get; }

    /// <summary>The day's exchange rates, when this instance loaded some.</summary>
    ICurrencyRates? CurrencyRates { get; }

    /// <summary>
    /// The interpreters the host runs scripts with, the same ones its skills use; a host must say, so a tool never
    /// runs another than the host was told.
    /// </summary>
    ScriptInterpreters Scripts { get; }

    /// <summary>A fetcher with the engine's guards around it. One per toolset, shared by its tools.</summary>
    IPageFetcher NewFetcher();

    /// <summary>
    /// Whether this turn is an eval's trial. A pack that remembers things leaves them alone during one, or each run
    /// would change the next. Read it on each call, because the same tools serve trials and real chats.
    /// </summary>
    bool InATrial => false;

    /// <summary>
    /// The places of the website this host serves (F127.7), each section, card and piece at its own address; one that
    /// has no site when the host serves none.
    /// </summary>
    ISitePlaces Places => NoSitePlaces.Instance;

    /// <summary>
    /// The files sent in this session, a photo or a PDF a tool reads by its name (F171.1); none when the host keeps
    /// none.
    /// </summary>
    ISessionFiles Files => NoSessionFiles.Instance;
}
