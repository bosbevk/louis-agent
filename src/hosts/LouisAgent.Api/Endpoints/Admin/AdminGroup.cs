using LouisAgent.Api.Endpoints.Routing;

namespace LouisAgent.Api.Endpoints.Admin;

/// <summary>
/// The <c>/admin</c> group behind its door, for the API's own admin routes and for whatever a library maps on it
/// (CL57): each caller gets its own group with the same door, asked before any route's own work, and the route table
/// says which calls are the admin's.
/// </summary>
public static class AdminGroup
{
    /// <summary>
    /// A guarded <c>/admin</c> group to map routes on. The key counts only on a host without accounts; with them, the
    /// operator is asked for.
    /// </summary>
    public static RouteGroupBuilder MapAdminGroup(this IEndpointRouteBuilder routes, string? adminKey)
    {
        var door = new AdminDoor(adminKey);
        var admin = routes.MapGroup("/admin").WithAccess(RouteAccess.AdminKey);
        ((IEndpointConventionBuilder)admin).Add(route =>
        {
            if (route.RequestDelegate is not { } behind) return;
            route.RequestDelegate = context => door.GuardAsync(context, behind);
            // The gate lets a call through to the door only where the route says it stands behind one.
            route.Metadata.Add(door);
        });
        return admin;
    }
}
