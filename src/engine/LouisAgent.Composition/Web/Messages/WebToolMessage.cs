using LouisAgent.Composition.Messages;
using System.ComponentModel;
using LouisAgent.Composition.Web.Messages.Holes.Fetch;
using LouisAgent.Composition.Web.Messages.Holes.Google;
using LouisAgent.Composition.Web.Messages.Holes.Quotes;
using LouisAgent.Composition.Web.Messages.Holes.Redirects;
using LouisAgent.Composition.Web.Messages.Holes.Rendering;
using LouisAgent.Composition.Web.Messages.Holes.Replay;
using LouisAgent.Composition.Web.Messages.Holes.Robots;
using LouisAgent.Composition.Web.Messages.Holes.Search;
using LouisAgent.Composition.Web.Messages.Holes.Searxng;
using LouisAgent.Composition.Web.Messages.Holes.Tavily;

namespace LouisAgent.Composition.Web.Messages;

/// <summary>Strings for the web toolset, returned to the model: what went wrong and what to do instead.</summary>
public enum WebToolMessage
{
    [Description("Error: query cannot be empty.")]
    SearchQueryEmpty,

    [Description("Error: freshness must be day, week, month or year.")]
    SearchFreshnessInvalid,

    [Description("Error: web search via {Provider} failed ({Reason}). Check the internet connection and try again.")]
    [Holes(typeof(SearchFailedHoles))]
    SearchFailed,

    [Description("Error: url must be an absolute http:// or https:// URL.")]
    FetchUrlInvalid,

    [Description("Error: {Url} returned HTTP {Status} {Reason}.")]
    [Holes(typeof(FetchHttpErrorHoles))]
    FetchHttpError,

    [Description("Error: {Url} is '{MediaType}', which cannot be read as text.")]
    [Holes(typeof(FetchNotTextHoles))]
    FetchNotText,

    [Description("Error: startIndex {StartIndex} is past the end of the content ({Length} characters).")]
    [Holes(typeof(FetchStartPastEndHoles))]
    FetchStartPastEnd,

    [Description("Error: the response is larger than {Megabytes} MB.")]
    [Holes(typeof(FetchTooLargeHoles))]
    FetchTooLarge,

    [Description("Error: could not fetch {Url} ({Reason}).")]
    [Holes(typeof(FetchFailedHoles))]
    FetchFailed,

    [Description("more than {Count} redirects")]
    [Holes(typeof(FetchTooManyRedirectsHoles))]
    FetchTooManyRedirects,

    [Description("redirect to unsupported scheme '{Scheme}'.")]
    [Holes(typeof(FetchRedirectSchemeHoles))]
    FetchRedirectScheme,

    [Description("""
        DuckDuckGo refused the automated search. For reliable search set Agent:TavilyApiKey (a licensed search API), or, for development and benchmarks, Agent:WebSearchProvider searxng with Agent:SearxngUrl (the SearXNG we run).
        """)]
    DuckDuckGoRefused,

    [Description("""
        Agent:WebSearchProvider tavily needs Agent:TavilyApiKey, a secret (a key from https://app.tavily.com).
        """)]
    TavilyNotConfigured,

    [Description("Tavily rejected the request ({Detail}). Check Agent:TavilyApiKey.")]
    [Holes(typeof(TavilyRejectedHoles))]
    TavilyRejected,

    [Description(
        "Tavily's limit was reached ({Detail}): the plan's searches for the month, or too many at once. Try again " +
        "later, or raise the plan at https://app.tavily.com.")]
    [Holes(typeof(TavilyLimitHoles))]
    TavilyLimit,

    [Description("Tavily search failed: HTTP {Status} {Detail}")]
    [Holes(typeof(TavilyFailedHoles))]
    TavilyFailed,

    [Description("""
        ReadRenderedPage needs a renderer: Agent:BrowserUrl (the headless Chrome we run) or Agent:TavilyApiKey (Tavily Extract). Without one, FetchUrl is the only way to read a page.
        """)]
    RenderNotConfigured,

    [Description(
        "couldn't render {Url}: {Reason}. If FetchUrl read it as empty too, the site blocks readers: mark what it " +
        "holds as unknown and move on.")]
    [Holes(typeof(RenderFailedHoles))]
    RenderFailed,

    [Description("the renderer returned no content for it")]
    RenderNoResult,

    [Description("no answer from the browser within {Seconds} s; the page was closed")]
    [Holes(typeof(RenderTimedOutHoles))]
    RenderTimedOut,

    [Description("Unknown Agent:WebSearchProvider '{Provider}'. Supported: {Supported}.")]
    [Holes(typeof(UnknownSearchProviderHoles))]
    UnknownSearchProvider,

    [Description("""
        Agent:WebSearchProvider searxng needs Agent:SearxngUrl: the address of the SearXNG we run (the compose file names it).
        """)]
    SearxngNotConfigured,

    [Description(
        "SearXNG at {Url} refused a JSON search (HTTP 403): its settings.yml needs json under search.formats.")]
    [Holes(typeof(SearxngJsonOffHoles))]
    SearxngJsonOff,

    [Description("No search engine behind SearXNG answered: {Reasons}. Try again later.")]
    [Holes(typeof(SearxngNoEngineAnsweredHoles))]
    SearxngNoEngineAnswered,

    [Description("SearXNG search failed: HTTP {Status} {Detail}")]
    [Holes(typeof(SearxngFailedHoles))]
    SearxngFailed,

    [Description("""
        Agent:PageRenderer chrome needs Agent:BrowserUrl: the headless Chrome's DevTools address (the compose file names it).
        """)]
    BrowserNotConfigured,

    [Description("The browser at {Url} didn't answer ({Reason}). Is the browser container running?")]
    [Holes(typeof(BrowserUnreachableHoles))]
    BrowserUnreachable,

    [Description("its version answer names no DevTools WebSocket")]
    BrowserNamesNoWebSocket,

    [Description("The page at {Url} couldn't run the browser's script: {Reason}.")]
    [Holes(typeof(BrowserScriptFailedHoles))]
    BrowserScriptFailed,

    [Description(
        "{Url} was not read in the recorded run, so this replay can't open it: replays read only recorded pages. " +
        "Treat what it holds as unknown.")]
    [Holes(typeof(ReplayMissHoles))]
    ReplayMiss,

    [Description(
        "The search '{Query}' was not run in the recorded run, so this replay has no results for it: replays answer " +
        "only recorded searches. Treat what it would find as unknown.")]
    [Holes(typeof(ReplaySearchMissHoles))]
    ReplaySearchMiss,

    [Description(
        "The recorded run never read the clock, so this replay can't tell the time: treat today's date and the time " +
        "as unknown.")]
    ReplayClockMiss,

    [Description("Unknown Agent:PageRenderer '{Renderer}'. Supported: {Supported}.")]
    [Holes(typeof(UnknownPageRendererHoles))]
    UnknownPageRenderer,

    [Description("it went on to {Address}, which isn't a public address")]
    [Holes(typeof(RenderBlockedAddressHoles))]
    RenderBlockedAddress,

    [Description("Google search quota exceeded ({Detail}). Try again later or raise the quota in Google Cloud.")]
    [Holes(typeof(GoogleQuotaExceededHoles))]
    GoogleQuotaExceeded,

    [Description("""
        Google rejected the request ({Detail}). Check Agent:GoogleSearchApiKey, Agent:GoogleSearchEngineId and that the Custom Search API is enabled.
        """)]
    [Holes(typeof(GoogleRejectedHoles))]
    GoogleRejected,

    [Description("Google search failed: HTTP {Status} {Detail}")]
    [Holes(typeof(GoogleFailedHoles))]
    GoogleFailed,

    [Description("No results for {Query} (via {Provider}). Try broader or different keywords.")]
    [Holes(typeof(NoSearchResultsHoles))]
    NoSearchResults,

    [Description("Search results for {Query} (via {Provider}):\n")]
    [Holes(typeof(SearchResultsHoles))]
    SearchResults,

    [Description("(no readable text)")] NoReadableText,

    [Description("\n[Showing characters {Start}-{End} of {Length}. Call {Tool} with startIndex={End} to continue.]")]
    [Holes(typeof(PageContinuesHoles))]
    PageContinues,

    [Description("""
        Agent:WebSearchProvider google needs both Agent:GoogleSearchApiKey, a secret, and Agent:GoogleSearchEngineId.
        """)]
    GoogleNotConfigured,

    [Description("Error: give the exact words to look for: the quote is empty.")]
    QuoteEmpty,

    [Description("Found: the quote is on {Url}.")]
    [Holes(typeof(QuoteFoundHoles))]
    QuoteFound,

    [Description(
        "Not found: the quote isn't on {Url}. Treat the value as unconfirmed: ask once more with stronger: true, or " +
        "say it couldn't be confirmed.")]
    [Holes(typeof(QuoteNotFoundHoles))]
    QuoteNotFound,

    [Description(
        "Error: '{Quote}' is only a price, and a price alone matches any product at that price on the page. Call " +
        "again with the product argument: the product's name as the page shows it.")]
    [Holes(typeof(QuoteOnlyAPriceHoles))]
    QuoteOnlyAPrice,

    [Description(
        "Not found with the product: {Url} has the quote, but not right after '{Product}' (within {Window} " +
        "characters, no other price between), so it may be another product's. Treat the value as unconfirmed.")]
    [Holes(typeof(QuoteNotWithProductHoles))]
    QuoteNotWithProduct,

    [Description(
        "Page empty: {Url} has no readable text (a page drawn with JavaScript that couldn't be rendered), so the " +
        "quote can't be checked. Treat the value as unconfirmed.")]
    [Holes(typeof(QuotePageEmptyHoles))]
    QuotePageEmpty,

    [Description("{Host}'s robots.txt disallows reading {Path}; not read.")]
    [Holes(typeof(RobotsDisallowsHoles))]
    RobotsDisallows,

    [Description("{Host}'s robots.txt couldn't be read ({Reason}); its pages are not read for an hour.")]
    [Holes(typeof(RobotsUnreachableHoles))]
    RobotsUnreachable,

    [Description("{Host} says no to AI readers ({Signal}); not read.")]
    [Holes(typeof(PageRefusesAiReadersHoles))]
    PageRefusesAiReaders,

    [Description(
        "Error: web access isn't set up on this host: it runs core alone, without the web library. Nothing on the " +
        "web can be searched, fetched or read here.")]
    WebAccessNotSetUp,
}
