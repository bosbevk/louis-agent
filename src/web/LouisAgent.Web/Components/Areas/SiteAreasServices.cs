using LouisAgent.Web.Access;
using LouisAgent.Web.Api;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Web.Components.Areas;

/// <summary>
/// Where a site names its areas, in its Program.cs: one call, each area registering what it needs, so a new site is a
/// few lines and can't forget a part. The chat's plumbing comes with it, whatever the site names, except the parts
/// the site registered itself, one per view where they remember something of a person.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
public static class SiteAreasServices
{
    /// <summary>Registers the chat's plumbing and the areas the site names in <paramref name="build"/>.</summary>
    public static IServiceCollection AddSiteAreas(this IServiceCollection services, Action<SiteAreasBuilder> build)
    {
        // What remembers something of the person is one per view, so what the program holds in its memory for one view
        // is in no other. A saved key lies in the browser's storage, and every view on that storage reads it.
        // A website's page is one view, an app can open several, and a page the host draws first is a view of its own.
        services.TryAddPerView<ChatSettings>();
        services.TryAddPerView<ChatStore>();
        services.TryAddPerView<AgentApi>();
        services.TryAddPerView<CurrencyState>();
        services.TryAddPerView<GuideDoor>();
        services.TryAddPerView<GuideKeeper>();

        // The words are the same for everyone, so the whole program shares them.
        services.TryAddSingleton(new ChatText());

        var areas = new SiteAreasBuilder();
        build(areas);
        areas.Register(services);

        // After the areas: a site that names accounts has their answers by now, and any other gets the ones without.
        services.TryAddScoped<IAccountAccess>(_ => NoAccountAccess.Instance);
        return services;
    }
}
