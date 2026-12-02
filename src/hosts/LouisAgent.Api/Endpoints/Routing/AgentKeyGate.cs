using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Messages;
using LouisAgent.Core.Guardrails.Auth;
using LouisAgent.Core.Messages;

namespace LouisAgent.Api.Endpoints.Routing;

/// <summary>
/// The key every API call must present, since the agent can run commands and write files: a route under <c>/v1</c>
/// is closed until the code opens it (ADR 0039). A person the accounts' cookie signed in counts in place of the key,
/// on a call the browser app made itself.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
internal static class AgentKeyGate
{
    /// <summary>
    /// Turns away a call to a route that needs the key and doesn't bring it, with a 401 in the API's error shape. The
    /// accounts' middleware must run first, for a signed-in person to be known.
    /// </summary>
    public static WebApplication UseAgentKey(this WebApplication app, string apiKey, OpenDoor? door = null)
    {
        app.Use((context, next) => GuardAsync(context, next, apiKey, door));
        return app;
    }

    /// <summary>
    /// With the key check off on purpose, every call is the operator's: each request is marked as if it brought the
    /// key, so every chat answers to it, as every route does.
    /// </summary>
    public static WebApplication UseNoKey(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            MarkKeyed(context);
            return next(context);
        });
        return app;
    }

    /// <summary>
    /// Who may call the route a request matched: outside <c>/v1</c> anyone (<see cref="RouteAccess.Open"/>), under it
    /// the route's mark, which is <see cref="RouteAccess.Key"/> when it has none. A path under <c>/v1</c> that matches
    /// no route is the API's own 404.
    /// </summary>
    internal static RouteAccess AccessFor(PathString path, Endpoint? endpoint) =>
        path.StartsWithSegments(ApiMap.Version) ? RouteAccessExtensions.AccessOf(endpoint) : RouteAccess.Open;

    /// <summary>Whether the call must carry the agent's key.</summary>
    internal static bool NeedsKey(PathString path, Endpoint? endpoint) => AccessFor(path, endpoint) == RouteAccess.Key;

    /// <summary>Where the gate marks a request that came with the key, which reaches every chat.</summary>
    private const string KeyedMark = "louis-agent.keyed";

    /// <summary>Marks a request as one that came with the key.</summary>
    internal static void MarkKeyed(HttpContext context) => context.Items[KeyedMark] = true;

    /// <summary>Whether the gate saw the key on this request.</summary>
    internal static bool IsKeyed(HttpContext context) => context.Items.ContainsKey(KeyedMark);

    /// <summary>Lets one call through, or answers it with why not.</summary>
    private static async Task GuardAsync(HttpContext context, RequestDelegate next, string apiKey, OpenDoor? door)
    {
        // The guide's door first: a visitor it admits passes, and one past the day's cap hears so. It is told
        // whether the key came, so an operator's run is no visitor.
        string? presented = context.Request.Headers["x-api-key"].FirstOrDefault();
        string? bearer = context.Request.Headers.Authorization.FirstOrDefault();
        bool keyed = HostAuth.HasKey(presented, bearer, apiKey);
        if (keyed) MarkKeyed(context);
        var answer = door is null ? OpenDoorAnswer.NotMine : await door.ConsiderAsync(context, keyed);
        if (answer == OpenDoorAnswer.Capped)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            await context.Response.WriteAsJsonAsync(ApiErrors.Body(ApiErrorKind.RateLimit, door!.CapReachedText()));
            return;
        }

        if (answer == OpenDoorAnswer.Pass || MayPass(context, keyed))
        {
            await next(context);
            return;
        }

        // The gate isn't an endpoint, so it writes the error's body itself.
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(ApiErrors.Body(ApiErrorKind.Authentication,
            MessageText.Format(ApiUserText.InvalidApiKey)));
    }

    /// <summary>An open route, the right key, or a signed-in person on the app's own call.</summary>
    private static bool MayPass(HttpContext context, bool keyed)
    {
        string? requestedWith = context.Request.Headers[HostAuth.RequestedWithHeader].FirstOrDefault();
        bool signedIn = context.User.Identity?.IsAuthenticated == true;
        return !NeedsKey(context.Request.Path, context.GetEndpoint()) || keyed
                                                                      || HostAuth.IsSignedIn(signedIn, requestedWith);
    }
}
