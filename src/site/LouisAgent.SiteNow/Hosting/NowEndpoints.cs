using LouisAgent.Api.Endpoints.Routing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.SiteNow.Hosting;

/// <summary>
/// Maps <c>GET /v1/site/now</c> on the API's group: the report of what we're busy with and what shipped lately, open
/// to anyone, since the page that shows it is public.
/// </summary>
/// <remarks>
/// On the API's own group, under <c>site/</c> and marked open as the site's other public routes are, so the key gate
/// lets a visitor through and the API's errors hold for it too.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
public static class NowEndpoints
{
    /// <summary>The route, answered from the one cache the host holds.</summary>
    public static IEndpointRouteBuilder MapSiteNow(this IEndpointRouteBuilder v1)
    {
        var handlers = new NowHandlers(v1.ServiceProvider.GetRequiredService<NowCache>());
        v1.MapGet("/site/now", handlers.ReportAsync).WithAccess(RouteAccess.Open);
        return v1;
    }
}
