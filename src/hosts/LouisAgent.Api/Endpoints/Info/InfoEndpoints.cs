using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Hosting;

namespace LouisAgent.Api.Endpoints.Info;

/// <summary>
/// What this instance is and has: its health, the price table and exchange rates it loaded and the data its packs
/// publish (public, for other hosts, the web app and anyone), the toolsets a session can load, the model, the roles and
/// the LLM profiles. The work is <c>InfoHandlers</c>'.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
internal static class InfoEndpoints
{
    /// <summary>
    /// The probe, the one route outside <c>/v1</c>: a load balancer or a compose health check calls it without a key.
    /// </summary>
    public static void MapHealth(this IEndpointRouteBuilder routes) =>
        routes.MapGet("/health", InfoHandlers.GetHealth).WithAccess(RouteAccess.Open);

    /// <summary>Adds the routes that describe this instance.</summary>
    public static void MapInfo(this IEndpointRouteBuilder routes, AgentHostContext host)
    {
        var handlers = new InfoHandlers(host, routes.ServiceProvider.GetRequiredService<ApiLimits>());

        // Public like /health: prices, rates and the display currency aren't secret, and another host fetches them
        // without the API key.
        routes.MapGet("/prices", handlers.GetPrices).WithAccess(RouteAccess.Open);
        routes.MapGet("/rates", handlers.GetRates).WithAccess(RouteAccess.Open);
        routes.MapGet("/rates/display", handlers.GetDisplay).WithAccess(RouteAccess.Open);

        // Open too: the sizes a client checks before it sends aren't secret, and a visitor's chat checks a file with
        // them before it is sent.
        routes.MapGet("/limits", handlers.GetLimits).WithAccess(RouteAccess.Open);

        // Open too: what the packs publish is free to read (ADR 0070), and the API serves it without knowing the pack.
        routes.MapGet("/feeds", InfoHandlers.GetFeeds).WithAccess(RouteAccess.Open);
        routes.MapGet("/feeds/{name}", InfoHandlers.GetFeed).WithAccess(RouteAccess.Open);
        routes.MapGet("/feeds/{name}/{id}", InfoHandlers.GetFeedItem).WithAccess(RouteAccess.Open);

        // What the chat's own page shows; the models' profiles are the operator's to pick from.
        routes.MapGet("/toolsets", handlers.GetToolsets).WithCallers(RouteCallers.Member);
        routes.MapGet("/model", handlers.GetModel).WithCallers(RouteCallers.Member);
        routes.MapGet("/roles", handlers.GetRoles).WithCallers(RouteCallers.Member);
        routes.MapGet("/llm-profiles", handlers.GetLlmProfiles).WithCallers(RouteCallers.Operator);

        // An agent on another server reads who answers here before it asks, and brings the key.
        routes.MapGet("/identities", handlers.GetIdentities).WithCallers(RouteCallers.Operator | RouteCallers.Key);
    }
}
