using LouisAgent.Abstractions.Web.Search;
using LouisAgent.Core.Config;
using LouisAgent.Core.Web.Abstractions.Choices;
using LouisAgent.Core.Web.Search.Setups;

namespace LouisAgent.Core.Web.Search;

/// <summary>
/// Picks the search engine you configured, or else the first one that's set up: Tavily, then Google, then SearXNG, then
/// DuckDuckGo. A missing setting never stops start-up; the search just tells the model what to set.
/// </summary>
/// <remarks>
/// Strategy, with a Null Object. The engines are a list of setups instead of a switch on the name, so adding an engine
/// is one new class. An engine that isn't set up gives a provider that explains what's missing, so nothing has to check
/// for null.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public static class WebSearchProviderFactory
{
    /// <summary>The engines, in the order we fall back to them.</summary>
    internal static IReadOnlyList<ISearchProviderSetup> Setups { get; } =
        [new TavilySetup(), new GoogleSetup(), new SearxngSetup(), new DuckDuckGoSetup()];

    /// <summary>Which engine these settings pick: the one named, or else the first that's set up.</summary>
    public static WebSearchProviderKind Resolve(AgentOptions options) => Pick(options).Kind;

    /// <summary>Whether the engine these settings pick is actually set up.</summary>
    public static bool IsReady(AgentOptions options) => Pick(options).IsReady(options);

    /// <summary>
    /// The engine you named, set up or not; with none named, the first that is set up, and DuckDuckGo, last, always is.
    /// </summary>
    private static ISearchProviderSetup Pick(AgentOptions options) => options.WebSearchProvider is { } named
        ? Setups.Single(setup => setup.Kind == named)
        : Setups.First(setup => setup.IsReady(options));

    /// <summary>
    /// The search these settings pick, or, when it isn't set up, one that tells the model what to set.
    /// </summary>
    public static IWebSearchProvider Create(AgentOptions options, HttpClient? http = null) =>
        Pick(options).Create(options, http);
}
