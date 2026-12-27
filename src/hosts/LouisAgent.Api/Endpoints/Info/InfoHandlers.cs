using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Contracts.Info;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Endpoints.Routing.Doors;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Feeds;
using LouisAgent.Api.Sessions;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Pricing.Rates;
using Microsoft.AspNetCore.Http.HttpResults;
using PricesAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Core.Pricing.Prices.PriceTable>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using RatesAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.ContentHttpResult,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using FeedAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.ContentHttpResult,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.Api.Endpoints.Info;

/// <summary>
/// What this instance is and has, as named methods: its health, the price table and exchange rates it loaded, its
/// display currency, the data its packs publish, the toolsets a session can load, its model, its roles and its LLM
/// profiles.
/// </summary>
/// <remarks>
/// Introduce Parameter Object (Fowler), with the object owning the behaviour: the routes share the host the agent was
/// built as (its prices, rates, display currency and model), so it lives here and each route is a named method a test
/// can call with no HTTP. Each returns <c>TypedResults</c> with its answers declared; the info replies are written with
/// <c>InfoJson.SnakeCase</c>, the price table with its own options, the rates as the text of our rates.json, and a
/// feed as the text its pack wrote.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
/// <param name="host">The host the agent was built as: its prices, rates, display currency and model.</param>
/// <param name="limits">The API's limits, whose sizes a client reads before it sends.</param>
internal sealed class InfoHandlers(AgentHostContext host, ApiLimits limits)
{
    // Worked out once: looking a symbol up goes through every culture .NET knows.
    private readonly Lazy<Dictionary<string, string>> _symbols = new(() => SymbolsOf(host));

    /// <summary>The probe: the instance is up.</summary>
    public static JsonHttpResult<HealthReply> GetHealth() =>
        TypedResults.Json(new HealthReply("ok"), InfoJson.SnakeCase);

    /// <summary>
    /// The price table this API's usage ledger prices with, for other hosts' <c>Agent:PricesUrl</c>; a 404 when there
    /// is none, so a caller falls back to its own file.
    /// </summary>
    public PricesAnswer GetPrices()
    {
        if (host.Prices.IsEmpty) return ApiErrors.NotFound(MessageText.Format(ApiUserText.NoPriceTable));
        return TypedResults.Json(host.Prices, PriceTable.Json);
    }

    /// <summary>
    /// The exchange rates this API loaded, in our rates.json format, for other hosts' <c>Agent:RatesUrl</c> and the web
    /// app; a 404 when it has none.
    /// </summary>
    public RatesAnswer GetRates()
    {
        if (host.Rates.IsEmpty) return ApiErrors.NotFound(MessageText.Format(ApiUserText.NoRates));
        return TypedResults.Text(host.Rates.ToJson(), "application/json");
    }

    /// <summary>
    /// What the web app needs to show costs in another currency: the server's display currency and a symbol for every
    /// currency in the rates, worked out here since the browser's .NET carries little culture data.
    /// </summary>
    public JsonHttpResult<DisplayReply> GetDisplay()
    {
        var display = host.Display;
        var reply = new DisplayReply(display.Code, display.Symbol, display.Base, display.RateAsOf ?? host.Rates.AsOf,
            _symbols.Value);
        return TypedResults.Json(reply, InfoJson.SnakeCase);
    }

    /// <summary>
    /// The toolsets a session can load: what each is for, and whether this instance has its settings.
    /// </summary>
    public JsonHttpResult<ToolsetsReply> GetToolsets(AgentEngineFactory engines)
    {
        var toolsets = engines.Catalog.Toolsets.Select(t => ToolsetRow.Of(t, engines.Context)).ToList();
        return TypedResults.Json(new ToolsetsReply(AgentSessions.DefaultToolsets, toolsets), InfoJson.SnakeCase);
    }

    /// <summary>The sizes a client checks before it sends: a chat's file, its files, and an admin's upload.</summary>
    public JsonHttpResult<LimitsReply> GetLimits() => TypedResults.Json(LimitsReply.Of(limits), InfoJson.SnakeCase);

    /// <summary>The model this instance answers with.</summary>
    public JsonHttpResult<ModelReply> GetModel() => TypedResults.Json(ModelReply.Of(host.Llm), InfoJson.SnakeCase);

    /// <summary>The roles a session can choose, per level.</summary>
    public JsonHttpResult<RolesReply> GetRoles(AgentEngineFactory engines) =>
        TypedResults.Json(RolesReply.Of(engines), InfoJson.SnakeCase);

    /// <summary>
    /// The identities a session can open as. On a host with accounts only a person reads what each is, who here is the
    /// operator, and another program reads their names.
    /// </summary>
    public JsonHttpResult<IdentitiesReply> GetIdentities(AgentEngineFactory engines, HttpContext context)
    {
        bool namesOnly = RouteDoors.HasAccounts(context.RequestServices) && !AgentKeyGate.IsSignedIn(context);
        return TypedResults.Json(namesOnly ? IdentitiesReply.NamesOf(engines) : IdentitiesReply.Of(engines),
            InfoJson.SnakeCase);
    }

    /// <summary>The pairs a session can open on, the default marked.</summary>
    public JsonHttpResult<LlmProfilesReply> GetLlmProfiles(AgentEngineFactory engines) =>
        TypedResults.Json(LlmProfilesReply.Of(engines.Pairs), InfoJson.SnakeCase);

    /// <summary>The data the packs publish (ADR 0070): each feed's name, what it is, and where to read it.</summary>
    public static JsonHttpResult<FeedsReply> GetFeeds(AgentEngineFactory engines)
    {
        var feeds = engines.Catalog.Feeds
            .Select(feed => new FeedRow(feed.Name, feed.Description, $"{ApiMap.Version}/feeds/{feed.Name}")).ToList();
        return TypedResults.Json(new FeedsReply(feeds), InfoJson.SnakeCase);
    }

    /// <summary>
    /// One feed's data, as the pack wrote it: the API passes the JSON on and knows nothing of its shape. A 404 for a
    /// name no pack publishes.
    /// </summary>
    public static async Task<FeedAnswer> GetFeed(string name, AgentEngineFactory engines,
        CancellationToken cancellationToken)
    {
        if (engines.Catalog.Feed(name) is not { } feed) return UnknownFeed(name);
        return TypedResults.Text(await feed.ReadJsonAsync(cancellationToken), "application/json");
    }

    /// <summary>One item of a feed, as the pack wrote it. A 404 for an unknown feed or item.</summary>
    public static async Task<FeedAnswer> GetFeedItem(string name, string id, AgentEngineFactory engines,
        CancellationToken cancellationToken)
    {
        if (engines.Catalog.Feed(name) is not { } feed) return UnknownFeed(name);
        if (await feed.ReadItemJsonAsync(id, cancellationToken) is not { } item)
        {
            var unknown = new UnknownFeedItemHoles(name, id);
            return ApiErrors.NotFound(MessageText.Format(ApiUserText.UnknownFeedItem, unknown));
        }

        return TypedResults.Text(item, "application/json");
    }

    /// <summary>The 404 for a feed no pack publishes.</summary>
    private static JsonHttpResult<ApiError> UnknownFeed(string name)
    {
        var unknown = new UnknownFeedHoles(name);
        return ApiErrors.NotFound(MessageText.Format(ApiUserText.UnknownFeed, unknown));
    }

    /// <summary>A symbol for each currency the rates and the price table name, told apart from the base's.</summary>
    private static Dictionary<string, string> SymbolsOf(AgentHostContext host) =>
        host.Rates.Rates.Keys
            .Append(host.Prices.Currency)
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToDictionary(code => code,
                code => DisplayCurrency.DistinctSymbol(code, DisplayCurrency.SymbolFor(code), host.Prices.Currency));
}
