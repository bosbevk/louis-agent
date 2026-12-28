using System.Security.Claims;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Abstractions.Tenancy.Operators;
using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Api.Endpoints.Admin;

namespace LouisAgent.Api.Endpoints.Routing.Doors;

/// <summary>
/// Who comes in at each route of a host with accounts, by the route's own mark. A person counts only once their tenant
/// is found, an operator's product counts only the operator, and a route that says nothing answers the operator alone.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
internal sealed class RouteDoors(ProductHosts products)
{
    /// <summary>
    /// Who hears that a path under <c>/v1</c> has no route: whoever is somebody, and nobody is told to sign in.
    /// </summary>
    internal const RouteCallers NoRoute = RouteCallers.SignedIn | RouteCallers.Key;

    /// <summary>The doors of this host; none when it has no accounts, and the key is then all that is asked.</summary>
    public static RouteDoors? Of(IServiceProvider services) =>
        HasAccounts(services) ? new RouteDoors(services.GetRequiredService<ProductHosts>()) : null;

    /// <summary>
    /// Whether a host has accounts: something that knows whose work a person's call is, or who the operator is. Every
    /// part of the API asks it here, so none takes a host with one of the two for a host without accounts.
    /// </summary>
    public static bool HasAccounts(IServiceProvider services)
    {
        var known = services.GetRequiredService<IServiceProviderIsService>();
        return known.IsService(typeof(ITenantAccess)) || known.IsService(typeof(IOperatorAccess));
    }

    /// <summary>
    /// Weighs a call against its route's mark, and marks the request as its person's when the route is for them.
    /// </summary>
    public async Task<RouteEntry> WeighAsync(HttpContext context, bool bringsKey)
    {
        var callers = CallersFor(context);
        // An admin route asks at a door of its own, before its work; one without that door is the operator's here.
        var route = context.GetEndpoint();
        bool isAdmins = RouteAccessExtensions.AccessOf(route) == RouteAccess.AdminKey && !AdminDoor.IsMissing(route);
        if (isAdmins || callers.HasFlag(RouteCallers.Anyone)) return new RouteEntry(MayPass: true, IsKeys: bringsKey);

        bool isOnTheWeb = AgentKeyGate.CookieCounts(context);
        if (callers.HasFlag(RouteCallers.SignedIn) && IsSignedIn(context, isOnTheWeb))
            return new RouteEntry(MayPass: true, IsPersons: true);

        // A person wins over the key, except where the key alone is asked for and nobody looks who is beside it.
        if (isOnTheWeb && callers != RouteCallers.Key)
            return new RouteEntry(await TryTakePersonAsync(context, callers), IsPersons: true);

        bool isKeys = bringsKey && callers.HasFlag(RouteCallers.Key);
        return new RouteEntry(isKeys, isKeys, isOnTheWeb);
    }

    /// <summary>
    /// Who may call what the request matched. A path under <c>/v1</c> that matched no route is the API's own 404; any
    /// other is a file's, or ASP.NET's own answer to a wrong method.
    /// </summary>
    private static RouteCallers CallersFor(HttpContext context)
    {
        if (context.GetEndpoint() is RouteEndpoint route) return RouteAccessExtensions.CallersOf(route);
        return IsInApi(context) ? NoRoute : RouteCallers.Anyone;
    }

    /// <summary>
    /// Whether somebody is signed in, whatever their tenant: under <c>/v1</c> only on the web's own call, as
    /// everywhere there.
    /// </summary>
    private static bool IsSignedIn(HttpContext context, bool isOnTheWeb) =>
        isOnTheWeb || (!IsInApi(context) && context.User.Identity?.IsAuthenticated == true);

    /// <summary>Whether the request is for the API and not for a page, a file or an account.</summary>
    private static bool IsInApi(HttpContext context) => context.Request.Path.StartsWithSegments(ApiMap.Version);

    /// <summary>
    /// Asks the host's accounts whose work a signed-in person's call is, and marks the request as theirs once that is
    /// known and the route is for them.
    /// </summary>
    private async Task<bool> TryTakePersonAsync(HttpContext context, RouteCallers callers)
    {
        string? product = products.ProductOf(context.Request.Host.Value);
        string? person = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (product is null || person is null) return false;

        // The choice comes from the sign-in's own notes and from nowhere else in the call, and is still only asked
        // about: the accounts answer from their database.
        if (context.RequestServices.GetService<ITenantAccess>() is not { } access) return false;
        string? chosen = OperatorSignIn.NoteOf(context, SignInNotes.Tenant);
        if (await access.FindScopeAsync(product, person, chosen, context.RequestAborted) is not { } scope) return false;

        // Being in the tenant is enough only at a customers' product, on a route that is its people's.
        bool isForMembers = callers.HasFlag(RouteCallers.Member) &&
                            products.Products[product].Audience == ProductAudience.Customers;
        if (!isForMembers && !await OperatorSignIn.IsOperatorAsync(context)) return false;

        AgentKeyGate.MarkSignedIn(context, scope);
        return true;
    }
}
