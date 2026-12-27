using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Routes;

namespace LouisAgent.Api.Endpoints.Routing.Doors;

/// <summary>
/// Names in the log, once a host with accounts has started, each of its routes that doesn't say who may call it. Such a
/// route answers only the operator, and the host runs on.
/// </summary>
internal static class UnmarkedRoutes
{
    /// <summary>Looks at the routes when the host has started, since a program maps its own until then.</summary>
    public static void LogOnceStarted(WebApplication app) => app.Lifetime.ApplicationStarted.Register(() =>
    {
        foreach (var route in FindIn(app))
        {
            var unmarked = new UnmarkedRouteHoles(Describe(route));
            app.Logger.Log(LogLevel.Warning, ApiLogMessage.RouteSaysNothing, unmarked);
        }
    });

    /// <summary>The routes that say nothing of who may call them, but for those no request is matched to.</summary>
    private static IEnumerable<RouteEndpoint> FindIn(IEndpointRouteBuilder app) => app.DataSources
        .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
        .Where(route => route.Metadata.GetMetadata<ISuppressMatchingMetadata>() is not { SuppressMatching: true })
        .Where(route => RouteAccessExtensions.CallersOf(route) == RouteCallers.None);

    /// <summary>A route as its methods and its path; one that takes any method, as its path.</summary>
    private static string Describe(RouteEndpoint route)
    {
        var methods = route.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [];
        return $"{string.Join(',', methods)} {route.RoutePattern.RawText}".TrimStart();
    }
}
