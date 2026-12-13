using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Packs.Files;
using LouisAgent.Abstractions.Pricing;
using LouisAgent.Abstractions.Sites;
using LouisAgent.Abstractions.Tools.Scripts;
using LouisAgent.Abstractions.Web.Browsing;
using LouisAgent.Abstractions.Web.Fetching;
using LouisAgent.Abstractions.Web.Rendering;
using LouisAgent.Abstractions.Web.Search;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Pricing.Rates;
using LouisAgent.Core.Sessions.Files;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Usage.Sinks;
using LouisAgent.Core.Web;

namespace LouisAgent.Core.Agent.Toolsets;

/// <summary>
/// What a toolset needs to build its tools for one engine: the settings, the web as the host gave it
/// (<see cref="IWebAccess"/>: the search provider, the browser if any, the renderer, a fetcher per call, all under the
/// host's robots policy and its replay store), <paramref name="Limits"/> the host set, which the delegation tools keep
/// to, <paramref name="Rates"/> as the host loaded them for the display currency, which <c>ConvertCurrency</c> uses
/// too, <paramref name="UsageSink"/> the engine's ledger, which the <c>agents</c> toolset writes a sub-session's
/// roll-up to, null when the ledger is off, and <paramref name="Replay"/> the process's one store of recorded answers,
/// null where none is kept.
/// </summary>
public sealed record ToolsetContext(
    AgentOptions Options,
    IWebAccess Web,
    EngineLimits Limits,
    ExchangeRates? Rates = null,
    IUsageSink? UsageSink = null,
    ReplayStore? Replay = null) : IPackContext
{
    /// <inheritdoc/>
    public string WorkspaceRoot => Options.WorkspaceRoot;

    /// <inheritdoc/>
    public ICurrencyRates? CurrencyRates => Rates;

    /// <inheritdoc/>
    public ScriptInterpreters Scripts => Options.Scripts;

    /// <inheritdoc/>
    public IWebSearchProvider WebSearch => Web.Search;

    /// <inheritdoc/>
    public IPageFetcher NewFetcher() => Web.NewFetcher();

    /// <inheritdoc/>
    public IPageRenderer Renderer => Web.Renderer;

    /// <inheritdoc/>
    public bool InATrial => SessionReplay.Current is { Web: not WebReplayMode.Off };

    /// <summary>
    /// The guarded browser, one per process so every engine shares it and its recordings; none without Chrome.
    /// </summary>
    public IWebBrowser? Browser => Web.Browser;

    /// <summary>
    /// The identities this instance runs, which the <c>agents</c> toolset asks among; none for a host given no
    /// identity.
    /// </summary>
    public IReadOnlyList<IAgentIdentity> Identities { get; init; } = [];

    /// <summary>The pairs this host offers, which the <c>agents</c> toolset sends a lookup agent's profile's from.</summary>
    public ModelPairs Pairs { get; init; } = ModelPairs.None;

    /// <summary>
    /// The places of the site this host serves, filled when it maps its site; empty for a host with none.
    /// </summary>
    public SitePlacesSlot Places { get; } = new();

    /// <inheritdoc/>
    ISitePlaces IPackContext.Places => Places;

    /// <summary>The files of whichever chat's turn is running when a tool asks.</summary>
    ISessionFiles IPackContext.Files => TurnSessionFiles.Instance;
}
