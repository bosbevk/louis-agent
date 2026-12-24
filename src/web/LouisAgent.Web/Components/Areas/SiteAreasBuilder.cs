using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Contracts.Site;
using LouisAgent.Web.Components.Admin;
using LouisAgent.Web.Components.Admin.Overview;
using LouisAgent.Web.Components.Areas.Focuses;
using LouisAgent.Web.Components.Areas.Overview;
using LouisAgent.Web.Components.Areas.Themes;
using LouisAgent.Web.Components.Chat.Shell;
using LouisAgent.Web.Components.Frames;
using LouisAgent.Web.Components.Packs;
using LouisAgent.Web.Components.Screens;
using LouisAgent.Web.Components.Site.Showroom;
using LouisAgent.Web.Controls.Site.Showroom;
using LouisAgent.Web.Controls.Widget.Bar;
using LouisAgent.Web.Controls.Widget.Bar.Opening;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Messages;
using LouisAgent.Web.Messages.Holes;
using LouisAgent.Web.Pages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Web.Components.Areas;

/// <summary>
/// Collects the areas a site names: the chat portal, the admin portal and the showroom are the framework's web's
/// own, and a library above it adds its own area through <see cref="Add"/>. An area named twice counts once.
/// </summary>
/// <remarks>
/// Builder (Gang of Four), open from outside as .NET's own setup calls are: the accounts' area is an extension method
/// in its own library, since the framework's web can't name it (dependencies point one way). With it a new site is a
/// few lines that can't forget a part. A name twice counts once, as <c>TryAdd</c> does, so nothing is thrown.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0084-every-site-is-built-on-the-frameworks-web.md">ADR 0084: every site is built on the framework's web</seealso>
/// <seealso href="https://refactoring.guru/design-patterns/builder">Builder (Refactoring.Guru)</seealso>
public sealed class SiteAreasBuilder
{
    private readonly List<SiteArea> _areas = [];
    private Type? _adminLayout;

    /// <summary>The chat portal: the address a screen hands a draft to, its chat page's.</summary>
    public SiteAreasBuilder Chat(string handoff = "chat") =>
        Add(new SiteArea("chat", services => services.TryAddPerView(_ => new ChatHandoff(handoff)), []));

    /// <summary>
    /// The admin's frame: the admin pages drawn inside <paramref name="layout"/>, which the admin's areas (the
    /// overview and the packs) plug into.
    /// </summary>
    public SiteAreasBuilder Admin(Type layout)
    {
        if (Named("admin")) return this;
        _adminLayout = layout;
        // The home's one ask for a refused key, which every area's card reports to.
        return Add(new SiteArea("admin", services => services.TryAddPerView<AdminAccess>(), FrameworkPages.Assemblies));
    }

    /// <summary>
    /// The packs' screens and uploads, with their page, their menu in the sidebar and their card on the home; each
    /// pack's own view is set by <paramref name="views"/>.
    /// </summary>
    public SiteAreasBuilder Packs(Action<PackViews>? views = null)
    {
        var packViews = new PackViews();
        views?.Invoke(packViews);
        return Add(new SiteArea("packs", services => services.TryAddSingleton(packViews), FrameworkPages.Assemblies,
            AdminLinks: typeof(PackMenu), AdminCard: typeof(PacksCard)));
    }

    /// <summary>
    /// The admin's overview: what the site's agents did, with its link in the sidebar and its card on the home, and
    /// the tools it counts, named by <paramref name="counts"/>.
    /// </summary>
    public SiteAreasBuilder Overview(Action<OverviewCountsBuilder>? counts = null)
    {
        // The tools it counts, by what the site calls them; none when it names none.
        var counted = new OverviewCountsBuilder();
        counts?.Invoke(counted);
        var overview = counted.Build();
        return Add(new SiteArea("overview", services => services.TryAddSingleton(overview), FrameworkPages.Assemblies,
            AdminLinks: typeof(OverviewLinks), AdminCard: typeof(OverviewCard)));
    }

    /// <summary>
    /// The showroom: the site's demos and the demos' windows; the guide's way in, its door, and the guide kept across
    /// the site's layouts are every site's.
    /// </summary>
    /// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0115-a-sites-showroom-is-an-area-of-the-framework.md">ADR 0115: a site's showroom is an area of the framework</seealso>
    public SiteAreasBuilder Showroom(ShowroomDemos demos) =>
        Add(new SiteArea("showroom", services =>
        {
            services.TryAddSingleton(demos);
            // Each view knows only its own windows, and whether its own guide is talking.
            services.TryAddPerView<AgentWindows>();
            services.TryAddPerView<GuideActivity>();
        }, []));

    /// <summary>
    /// What the site's guide offers to be asked: the questions its bar shows as chips while it waits.
    /// </summary>
    public SiteAreasBuilder Suggestions(params string[] questions)
    {
        var suggestions = new AgentSuggestions(questions);
        return Add(new SiteArea("suggestions", services => services.TryAddSingleton(suggestions), []));
    }

    /// <summary>
    /// How the site's guide's bar opens: on a press of its orb, or while the pointer is over it.
    /// </summary>
    public SiteAreasBuilder BarOpens(BarOpens opens)
    {
        var opening = new BarOpening(opens);
        return Add(new SiteArea("bar-opening", services => services.TryAddSingleton(opening), []));
    }

    /// <summary>
    /// The site's style follows the visitor's clock until they pick one: dark from five in the afternoon until eight
    /// in the morning, light by day. Its page says the same on its <c>&lt;html&gt;</c>.
    /// </summary>
    public SiteAreasBuilder StyleByClock()
    {
        var byClock = new StyleByClock();
        return Add(new SiteArea("style-by-clock", services => services.TryAddSingleton(byClock), []));
    }

    /// <summary>
    /// Each part's focus: the focus a page takes from its address, which the guide's widget sends with the
    /// page, so the site's agent reads that part's rules.
    /// </summary>
    public SiteAreasBuilder Focuses(Action<SiteFocusesBuilder> focuses)
    {
        var parts = new SiteFocusesBuilder();
        focuses(parts);
        var named = parts.Build();
        return Add(new SiteArea("focuses", services => services.TryAddSingleton(named), []));
    }

    /// <summary>A library's area, by its name; one named before stays.</summary>
    public SiteAreasBuilder Add(SiteArea area)
    {
        if (!Named(area.Name)) _areas.Add(area);
        return this;
    }

    /// <summary>
    /// Registers each area's services, the site's frames when it has admin or account pages, and the areas once.
    /// </summary>
    internal void Register(IServiceCollection services)
    {
        // An area that plugs into the admin needs its frame: refused here, at start-up, with the cure.
        if (_adminLayout is null && _areas.FirstOrDefault(area => area.InTheAdmin) is { } stray)
        {
            var withoutFrame = new AdminAreaWithoutFrameHoles(stray.Name);
            throw new InvalidOperationException(
                MessageText.Format(WebErrorMessage.AdminAreaWithoutFrame, withoutFrame));
        }

        foreach (var area in _areas) area.Services(services);

        // Each frame falls back to the other: a site with only one of the two still draws both kinds of page.
        var accountLayout = _areas.Select(area => area.AccountLayout).OfType<Type>().FirstOrDefault();
        if ((_adminLayout ?? accountLayout) is { } admin)
            services.TryAddSingleton(new SiteFrames(admin, accountLayout ?? admin));
        var areas = new SiteAreas(_areas);
        services.TryAddSingleton(areas);
        // The host draws the areas' pages for a search engine too, told through the API's contract.
        var pages = new SitePageAssemblies(areas.PageAssemblies);
        services.TryAddSingleton(pages);
    }

    /// <summary>Whether an area by this name is named already.</summary>
    private bool Named(string name) =>
        _areas.Any(area => string.Equals(area.Name, name, StringComparison.OrdinalIgnoreCase));
}
