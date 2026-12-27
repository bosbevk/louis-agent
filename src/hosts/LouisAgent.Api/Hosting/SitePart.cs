using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Site;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Hosting;

/// <summary>
/// A site as a part of a web host (F140.2), and the two doors a site has for what is its own: <c>Site&lt;App&gt;()</c>
/// serves its files and its pages, <c>Pages(…)</c> adds pages of its own in the pages stage, and <c>Routes(…)</c>
/// routes of its own on the API's group in the routes stage.
/// </summary>
/// <remarks>
/// Louis's pick, 2026-11-30, over a site's own <see cref="HostPart"/> class and over leaving them in the program: every
/// site uses the same two doors. His two rules hold here: a callback runs at its stage, never while the builder is
/// being configured, and <c>Routes(…)</c> is handed the API's own group, not a new one, so the API's key rule and its
/// errors hold for a site's routes. Within a stage the order is the order named, so pages named before the site come
/// before its fallback.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
public static class SitePart
{
    /// <summary>
    /// Serves the site <typeparamref name="TApp"/> is the app of: its files, then its pages, every address that isn't
    /// a file or a route, with what its pages ask for and the word its landing's sections sit under, when it has one.
    /// </summary>
    public static LouisAgentBuilder Site<TApp>(this LouisAgentBuilder agent,
        Action<IServiceCollection>? pageServices = null, string? home = null)
    {
        var site = typeof(TApp).Assembly;
        // On a group, so the route a developer's run adds for files made since it started is marked as the others are.
        agent.Services.AddSingleton(new HostPart(HostStage.Files,
            stage => stage.App.MapGroup("").WithAccess(RouteAccess.Open).MapStaticAssets()));
        agent.Services.AddSingleton(new HostPart(HostStage.Pages,
            stage => stage.App.MapLouisAgentSite(site, pageServices ?? (_ => { }), home: home)));
        return agent;
    }

    /// <summary>Adds pages of the site's own, in the pages stage, in the order they are named.</summary>
    public static LouisAgentBuilder Pages(this LouisAgentBuilder agent, Action<WebApplication> pages)
    {
        agent.Services.AddSingleton(new HostPart(HostStage.Pages, stage => pages(stage.App)));
        return agent;
    }

    /// <summary>Adds routes of the site's own, on the API's group, in the routes stage.</summary>
    public static LouisAgentBuilder Routes(this LouisAgentBuilder agent, Action<RouteGroupBuilder> routes)
    {
        agent.Services.AddSingleton(new HostPart(HostStage.Routes, stage => routes(stage.Group)));
        return agent;
    }
}
