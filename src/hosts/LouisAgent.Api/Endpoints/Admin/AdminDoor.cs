using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Admin;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Endpoints.Routing.Doors;
using LouisAgent.Api.Messages;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LouisAgent.Api.Endpoints.Admin;

/// <summary>
/// Who may come through to an admin route. On a host with accounts that is the operator, signed in on the web's own
/// call, and no key opens it; on a host without them it is whoever brings the admin key.
/// </summary>
/// <remarks>
/// It stands around the whole route and not among its filters, which run once the body was read: whoever may not come
/// through learns nothing of what the route takes.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
internal sealed class AdminDoor(string? adminKey)
{
    /// <summary>
    /// Whether a route carries the admin's mark and doesn't stand behind this door, which only the admin group puts
    /// around one. The mark alone lets nobody in.
    /// </summary>
    public static bool IsMissing(Endpoint? route) =>
        RouteAccessExtensions.AccessOf(route) == RouteAccess.AdminKey &&
        route?.Metadata.GetMetadata<AdminDoor>() is null;

    /// <summary>Lets the call through to its route, or answers it with why not.</summary>
    public async Task GuardAsync(HttpContext context, RequestDelegate route)
    {
        var refusal = RouteDoors.HasAccounts(context.RequestServices)
            ? await FindRefusalOfPersonAsync(context)
            : FindRefusalOfKey(context.Request);
        if (refusal is null) await route(context);
        else await refusal.ExecuteAsync(context);
    }

    /// <summary>
    /// The refusal of whoever is signed in; none when they are the operator here. A call with nobody signed in is
    /// unauthorized, and everybody else is answered as on a route that isn't there.
    /// </summary>
    private static async Task<JsonHttpResult<ApiError>?> FindRefusalOfPersonAsync(HttpContext context)
    {
        if (!AgentKeyGate.CookieCounts(context))
            return ApiErrors.Unauthorized(MessageText.Format(ApiUserText.InvalidApiKey));

        bool isOperator = await OperatorSignIn.IsOperatorAsync(context);
        return isOperator ? null : AgentKeyGate.UnknownRoute(context.Request);
    }

    /// <summary>
    /// The refusal of the key a call brings; none when it is the right one. With no key set up it says what to set.
    /// </summary>
    private JsonHttpResult<ApiError>? FindRefusalOfKey(HttpRequest request) =>
        AdminGate.Check(adminKey, AdminGate.Presented(request)) switch
        {
            AdminAccess.Allowed => null,
            AdminAccess.Closed => ApiErrors.Forbidden(MessageText.Format(ApiUserText.AdminClosed)),
            _ => ApiErrors.Unauthorized(MessageText.Format(ApiUserText.InvalidApiKey))
        };
}
