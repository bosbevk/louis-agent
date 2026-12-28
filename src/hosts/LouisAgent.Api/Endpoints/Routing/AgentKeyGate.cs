using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Admin;
using LouisAgent.Api.Endpoints.Routing.Doors;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Routes;
using LouisAgent.Core.Guardrails.Auth;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LouisAgent.Api.Endpoints.Routing;

/// <summary>
/// The key every API call must present, since the agent can run commands and write files: a route under <c>/v1</c>
/// is closed until the code opens it (ADR 0039). On a host with accounts the route's own mark says who comes in, which
/// <see cref="RouteDoors"/> weighs, and whom it let in is marked on the request, the one place the rest reads that
/// from.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
internal static class AgentKeyGate
{
    /// <summary>
    /// Turns away a call to a route that needs the key and doesn't bring it, with a 401 in the API's error shape. The
    /// accounts' middleware must run first, for a signed-in person to be known.
    /// </summary>
    public static WebApplication UseAgentKey(this WebApplication app, string apiKey, OpenDoor? door = null)
    {
        var products = app.Services.GetService<ProductHosts>();
        var doors = RouteDoors.Of(app.Services);
        if (doors is not null) UnmarkedRoutes.LogOnceStarted(app);
        app.Use((context, next) =>
        {
            // Without accounts nothing else would ask who calls an admin route that stands behind no door.
            bool isNobodys = doors is null && AdminDoor.IsMissing(context.GetEndpoint());
            return isNobodys || IsAtNoProduct(context, apiKey, products)
                ? AnswerNothingAsync(context)
                : GuardAsync(context, next, apiKey, door, doors);
        });
        return app;
    }

    /// <summary>
    /// With the key check off on purpose, a call made to this machine is the operator's, marked as if it brought the
    /// key and as open mode, so the record names no one. One made to another name, or shown by a browser to come from
    /// another site's page, gets a 403, though such a page may still load a path outside <c>/v1</c>.
    /// </summary>
    public static WebApplication UseNoKey(this WebApplication app)
    {
        app.Use(GuardWithoutKeyAsync);
        return app;
    }

    /// <summary>
    /// Who may call the route a request matched: outside <c>/v1</c> anyone (<see cref="RouteAccess.Open"/>), under it
    /// the route's mark, which is <see cref="RouteAccess.Key"/> when it has none. A path under <c>/v1</c> that matches
    /// no route is the API's own 404.
    /// </summary>
    internal static RouteAccess AccessFor(PathString path, Endpoint? endpoint) =>
        path.StartsWithSegments(ApiMap.Version) ? RouteAccessExtensions.AccessOf(endpoint) : RouteAccess.Open;

    /// <summary>The header a browser says in how far away the page that makes a request is.</summary>
    private const string FetchSiteHeader = "Sec-Fetch-Site";

    /// <summary>Where the gate marks a request that came with the key, which reaches every chat.</summary>
    private const string KeyedMark = "louis-agent.keyed";

    /// <summary>Marks a request as one that came with the key.</summary>
    internal static void MarkKeyed(HttpContext context) => context.Items[KeyedMark] = true;

    /// <summary>
    /// Whether this request is the key's: the gate saw the key, and no person the accounts know beside it.
    /// </summary>
    internal static bool IsKeyed(HttpContext context) => context.Items.ContainsKey(KeyedMark);

    /// <summary>Where the gate marks a request whose signed-in person it took, on the web's own call.</summary>
    private const string SignedInMark = "louis-agent.signed-in";

    /// <summary>
    /// Whether the gate took the cookie's person on this request. It is the one thing that makes a request a person's:
    /// a cookie on any other call, and somebody who has no tenant here, are nobody.
    /// </summary>
    internal static bool IsSignedIn(HttpContext context) => context.Items.ContainsKey(SignedInMark);

    /// <summary>Where the gate keeps whose work a signed-in person's request is.</summary>
    private const string ScopeMark = "louis-agent.scope";

    /// <summary>
    /// Marks a request as its signed-in person's, with whose work it is; that is none only on a host whose accounts
    /// know no tenants.
    /// </summary>
    internal static void MarkSignedIn(HttpContext context, TenantScope? scope)
    {
        context.Items[SignedInMark] = true;
        if (scope is not null) context.Items[ScopeMark] = scope;
    }

    /// <summary>
    /// Whose work the request is, as the host's accounts said while it came in; none when they were asked about nobody.
    /// </summary>
    internal static TenantScope? ScopeOf(HttpContext context) => context.Items[ScopeMark] as TenantScope;

    /// <summary>Where the gate marks a request let in with the key check off, apart from one with the key.</summary>
    private const string OpenModeMark = "louis-agent.open-mode";

    /// <summary>Whether the key check was off for this request, so whoever called acts as the operator.</summary>
    internal static bool IsOpenMode(HttpContext context) => context.Items.ContainsKey(OpenModeMark);

    /// <summary>Lets a call to this machine through as the operator's, or answers it with why not.</summary>
    private static async Task GuardWithoutKeyAsync(HttpContext context, RequestDelegate next)
    {
        // Both are looked at: a site that points its own name at this machine reads with no origin, so only the host
        // gives it away, and a page that calls this machine by its address is given away only by its origin.
        var request = context.Request;
        bool isAllowed = ThisMachine.IsHost(request.Host.Host) && ThisMachine.AllowsOrigins(request.Headers.Origin);

        // A page that only loads an address names no origin. Its load is refused where it could start work; the web
        // app's own pages may still be linked to from another site.
        if (request.Path.StartsWithSegments(ApiMap.Version))
        {
            string[] fetchSites = request.Headers.GetCommaSeparatedValues(FetchSiteHeader);
            isAllowed &= ThisMachine.AllowsLoad(request.Headers.Origin, fetchSites);
        }

        if (!isAllowed)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(ApiErrors.Body(ApiErrorKind.Permission,
                MessageText.Format(ApiUserText.OnlyThisMachine)));
            return;
        }

        if (AdminDoor.IsMissing(context.GetEndpoint()))
        {
            await AnswerNothingAsync(context);
            return;
        }

        MarkKeyed(context);
        context.Items[OpenModeMark] = true;
        await next(context);
    }

    /// <summary>
    /// Whether the call is under <c>/v1</c>, without the key, at an address no product lists. It is asked before the
    /// door, so such a visitor is never counted.
    /// </summary>
    private static bool IsAtNoProduct(HttpContext context, string apiKey, ProductHosts? products) =>
        products is not null && context.Request.Path.StartsWithSegments(ApiMap.Version) &&
        products.Refuses(context.Request.Host.Value) && !BringsKey(context, apiKey);

    /// <summary>
    /// Answers a call as a route that isn't there: in the API's own words under <c>/v1</c>, and bare outside it.
    /// </summary>
    private static Task AnswerNothingAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments(ApiMap.Version))
            return UnknownRoute(context.Request).ExecuteAsync(context);

        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }

    /// <summary>The answer of a route that isn't there, so the call learns nothing.</summary>
    internal static JsonHttpResult<ApiError> UnknownRoute(HttpRequest request)
    {
        request.Path.StartsWithSegments(ApiMap.Version, out var rest);
        var unknown = new UnknownRouteHoles(rest.Value?.TrimStart('/') ?? "");
        return ApiErrors.NotFound(MessageText.Format(ApiUserText.UnknownRoute, unknown));
    }

    /// <summary>Whether the request brings the API's key, in either header that carries one.</summary>
    private static bool BringsKey(HttpContext context, string apiKey)
    {
        string? presented = context.Request.Headers["x-api-key"].FirstOrDefault();
        string? bearer = context.Request.Headers.Authorization.FirstOrDefault();
        return HostAuth.HasKey(presented, bearer, apiKey);
    }

    /// <summary>Lets one call through, or answers it with why not.</summary>
    private static async Task GuardAsync(HttpContext context, RequestDelegate next, string apiKey, OpenDoor? door,
        RouteDoors? doors)
    {
        // On a host with accounts the route's own mark says who comes in; without them the key is all there is to ask.
        bool bringsKey = BringsKey(context, apiKey);
        var entry = doors is null
            ? WeighWithoutAccounts(context, bringsKey)
            : await doors.WeighAsync(context, bringsKey);

        // A person wins over the key, so one the route isn't for isn't let in by it either, nor as a visitor.
        bool isRefusedPerson = entry is { IsPersons: true, MayPass: false };
        if (bringsKey && isRefusedPerson)
        {
            await AnswerNothingAsync(context);
            return;
        }

        if (entry.IsKeys) MarkKeyed(context);

        // Then the guide's door: a visitor it admits passes, and one past the day's cap hears so. It is told whether
        // the key counts, so an operator's run is no visitor.
        var answer = door is null ? OpenDoorAnswer.NotMine : await door.ConsiderAsync(context, entry.IsKeys);
        if (answer == OpenDoorAnswer.Capped)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            await context.Response.WriteAsJsonAsync(ApiErrors.Body(ApiErrorKind.RateLimit, door!.CapReachedText()));
            return;
        }

        if (answer == OpenDoorAnswer.Pass || entry.MayPass)
        {
            await next(context);
            return;
        }

        if (isRefusedPerson)
        {
            await AnswerNothingAsync(context);
            return;
        }

        // The gate isn't an endpoint, so it writes the error's body itself.
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(ApiErrors.Body(ApiErrorKind.Authentication,
            MessageText.Format(ApiUserText.InvalidApiKey)));
    }

    /// <summary>
    /// Weighs a call on a host whose accounts know no tenants, or that has none: by the route's access alone, a
    /// signed-in person counting where the key does.
    /// </summary>
    private static RouteEntry WeighWithoutAccounts(HttpContext context, bool bringsKey)
    {
        var access = AccessFor(context.Request.Path, context.GetEndpoint());
        bool signedIn = access == RouteAccess.Key && CookieCounts(context);
        if (signedIn) MarkSignedIn(context, scope: null);
        return new RouteEntry(MayPass(access, bringsKey, signedIn), bringsKey, signedIn);
    }

    /// <summary>
    /// A route the gate doesn't guard, the right key, or, on a key route, a signed-in person on the app's own call; a
    /// route only the key opens takes the key alone.
    /// </summary>
    private static bool MayPass(RouteAccess access, bool keyed, bool signedIn) =>
        access switch
        {
            RouteAccess.Key => keyed || signedIn,
            RouteAccess.HostKey => keyed,
            _ => true
        };

    /// <summary>Whether the cookie's person counts on this request: signed in, on a call the web made itself.</summary>
    internal static bool CookieCounts(HttpContext context)
    {
        string? requestedWith = context.Request.Headers[HostAuth.RequestedWithHeader].FirstOrDefault();
        return HostAuth.IsSignedIn(context.User.Identity?.IsAuthenticated == true, requestedWith);
    }
}
