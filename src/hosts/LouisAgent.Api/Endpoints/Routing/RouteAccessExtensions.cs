using LouisAgent.Abstractions.Tenancy.Routes;
using Microsoft.AspNetCore.StaticAssets;

namespace LouisAgent.Api.Endpoints.Routing;

/// <summary>
/// Marks a route with who may call it, and reads the mark back; the mark is endpoint metadata, so the route carries
/// it. Public since F142, for a host's own routes.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public static class RouteAccessExtensions
{
    /// <summary>Marks the route, or every route of the group, as <paramref name="access"/>.</summary>
    public static TBuilder WithAccess<TBuilder>(this TBuilder builder, RouteAccess access)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(access);

    /// <summary>
    /// Says who may call the route, or every route of the group, on a host with accounts; it changes nothing on a host
    /// without them.
    /// </summary>
    public static TBuilder WithCallers<TBuilder>(this TBuilder builder, RouteCallers callers)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(callers);

    /// <summary>
    /// The route's mark (the last one set, so a route can narrow its group's); <see cref="RouteAccess.Key"/>, the
    /// enum's default, when it has none.
    /// </summary>
    public static RouteAccess AccessOf(Endpoint? endpoint) =>
        endpoint?.Metadata.OfType<RouteAccess>().LastOrDefault() ?? default;

    /// <summary>
    /// Who the route says may call it on a host with accounts, by the last mark set of either kind; none when it says
    /// nothing. A site's published file is anyone's.
    /// </summary>
    public static RouteCallers CallersOf(Endpoint endpoint)
    {
        if (endpoint.Metadata.GetMetadata<StaticAssetDescriptor>() is not null) return RouteCallers.Anyone;
        return endpoint.Metadata.Select(ReadCallers).LastOrDefault(callers => callers is not null) ?? RouteCallers.None;
    }

    /// <summary>
    /// What one piece of a route's metadata says of its callers; none when it is no such mark. The key's own mark is
    /// what a route has that nobody marked, so it says nothing of which people may call.
    /// </summary>
    private static RouteCallers? ReadCallers(object metadata) => metadata switch
    {
        RouteCallers callers => callers,
        RouteAccess.Open => RouteCallers.Anyone,
        RouteAccess.HostKey => RouteCallers.Key,
        RouteAccess.AdminKey => RouteCallers.Operator,
        _ => null
    };
}
