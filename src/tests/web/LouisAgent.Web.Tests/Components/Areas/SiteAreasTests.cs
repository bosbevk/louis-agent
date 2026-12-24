using LouisAgent.Api.Contracts.Site;
using LouisAgent.Web.Api;
using LouisAgent.Web.Components.Admin;
using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Components.Areas.Themes;
using LouisAgent.Web.Components.Chat.Shell;
using LouisAgent.Web.Components.Frames;
using LouisAgent.Web.Components.Site.Showroom;
using LouisAgent.Web.Controls.Site.Showroom;
using LouisAgent.Web.Controls.Widget.Bar;
using LouisAgent.Web.Controls.Widget.Bar.Opening;
using LouisAgent.Web.Controls.Widget.Door;
using LouisAgent.Web.Pages;
using LouisAgent.Web.Storage;
using LouisAgent.Web.Text;
using LouisAgent.Web.Usage;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Components.Areas;

/// <summary>
/// A site names the areas it uses in one call, and each area registers what it needs: its services, its
/// frame and its pages. The chat plumbing is every site's, since a guide in a corner runs on it with no chat portal.
/// </summary>
public class SiteAreasTests
{
    /// <summary>One layout a site gives its admin pages, and another its account pages.</summary>
    private sealed class AdminLayout;

    /// <summary>The account pages' layout.</summary>
    private sealed class AccountLayout;

    /// <summary>A library's admin link, as the evals area gives one.</summary>
    private sealed class SomeLinks;

    /// <summary>A service only a library's area registers.</summary>
    private sealed class LibraryService;

    /// <summary>The services a site gets for the areas it names.</summary>
    private static ServiceCollection Named(Action<SiteAreasBuilder> build)
    {
        var services = new ServiceCollection();
        services.AddSiteAreas(build);
        return services;
    }

    /// <summary>Whether a service is registered.</summary>
    private static bool Has<T>(IServiceCollection services) => services.Any(d => d.ServiceType == typeof(T));

    /// <summary>The one instance registered for a service.</summary>
    private static T One<T>(IServiceCollection services) =>
        (T)services.Single(d => d.ServiceType == typeof(T)).ImplementationInstance!;

    /// <summary>
    /// With no area named, the chat plumbing is there, as the guide in a corner needs it, the door a button asks the
    /// chat through with it, and a site's own words stay.
    /// </summary>
    [Test]
    public void WithNoArea_TheChatPlumbingIsThere_AndASitesOwnWordsStay()
    {
        var words = new ChatText { Suggested = "Voorgestel" };
        var services = new ServiceCollection();
        services.AddSingleton(words);

        services.AddSiteAreas(_ => { });

        Assert.Multiple(() =>
        {
            Assert.That(Has<ChatSettings>(services) && Has<ChatStore>(services) && Has<AgentApi>(services) &&
                        Has<CurrencyState>(services), Is.True);
            Assert.That(Has<GuideDoor>(services), Is.True, "every site's buttons can reach its chat");
            Assert.That(One<ChatText>(services), Is.SameAs(words));
            Assert.That(One<SiteAreas>(services).Names, Is.Empty);
            Assert.That(Has<SiteFrames>(services) || Has<ChatHandoff>(services), Is.False);
        });
    }

    /// <summary>
    /// What remembers something of a visitor is there on every site, the showroom named or not, and is registered to
    /// be one for each view.
    /// </summary>
    [TestCase(typeof(ChatSettings))]
    [TestCase(typeof(ChatStore))]
    [TestCase(typeof(GuideDoor))]
    [TestCase(typeof(GuideKeeper))]
    public void WithNoArea_WhatRemembersAVisitor_IsKeptPerView(Type remembers)
    {
        var registered = Named(_ => { }).Where(service => service.ServiceType == remembers);

        Assert.That(registered.Select(service => service.Lifetime), Is.EqualTo(new[] { ServiceLifetime.Scoped }));
    }

    /// <summary>The areas that keep something of a person: the chat portal, the admin and the showroom.</summary>
    private static void NameAreasThatRemember(SiteAreasBuilder areas) =>
        areas.Chat().Admin(typeof(AdminLayout)).Showroom(new ShowroomDemos([]));

    /// <summary>
    /// A site that registers a part that keeps something of a person as one for the whole program, or as a new one
    /// for each ask, is refused at start-up, told which part, how it registered it and what to write instead.
    /// </summary>
    [TestCase(typeof(ChatSettings), ServiceLifetime.Singleton)]
    [TestCase(typeof(ChatStore), ServiceLifetime.Singleton)]
    [TestCase(typeof(AgentApi), ServiceLifetime.Singleton)]
    [TestCase(typeof(CurrencyState), ServiceLifetime.Singleton)]
    [TestCase(typeof(GuideDoor), ServiceLifetime.Singleton)]
    [TestCase(typeof(GuideKeeper), ServiceLifetime.Singleton)]
    [TestCase(typeof(ChatHandoff), ServiceLifetime.Singleton)]
    [TestCase(typeof(AdminAccess), ServiceLifetime.Singleton)]
    [TestCase(typeof(AgentWindows), ServiceLifetime.Singleton)]
    [TestCase(typeof(GuideActivity), ServiceLifetime.Singleton)]
    [TestCase(typeof(ChatSettings), ServiceLifetime.Transient)]
    public void APartNotKeptPerView_IsRefused_ByItsName(Type part, ServiceLifetime lifetime)
    {
        IServiceCollection services = new ServiceCollection();
        services.Add(ServiceDescriptor.Describe(part, part, lifetime));

        Assert.That(() => services.AddSiteAreas(NameAreasThatRemember), Throws.InvalidOperationException
            .With.Message.Contains($"registers {part.Name} as {lifetime},")
            .And.Message.Contains("Register it with AddScoped, before AddSiteAreas."));
    }

    /// <summary>A site's own settings, registered one per view, are kept, and two views get two.</summary>
    [Test]
    public void ASitesOwnSettings_OnePerView_AreKept()
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => new ChatSettings { ShowCardAnswers = true });
        services.AddSiteAreas(_ => { });
        using var site = services.BuildServiceProvider();
        using var view = site.CreateScope();
        using var another = site.CreateScope();

        var mine = view.ServiceProvider.GetRequiredService<ChatSettings>();
        var theirs = another.ServiceProvider.GetRequiredService<ChatSettings>();

        Assert.Multiple(() =>
        {
            Assert.That(mine.ShowCardAnswers && theirs.ShowCardAnswers, Is.True, "the site's own");
            Assert.That(theirs, Is.Not.SameAs(mine), "one for each view");
        });
    }

    /// <summary>
    /// A part registered under a key is the site's own business, since nothing of the framework's asks for it.
    /// </summary>
    [Test]
    public void APartUnderAKey_IsNotRefused()
    {
        var services = new ServiceCollection();
        services.AddKeyedSingleton<ChatSettings>("mine");

        Assert.That(() => services.AddSiteAreas(_ => { }), Throws.Nothing);
    }

    /// <summary>Each area the framework's web names registers its services, its frame and its pages.</summary>
    [Test]
    public void EachArea_RegistersItsServicesItsFrameAndItsPages()
    {
        var services = Named(areas => areas.Chat().Admin(typeof(AdminLayout)).Showroom(new ShowroomDemos([])));

        var areas = One<SiteAreas>(services);
        Assert.Multiple(() =>
        {
            Assert.That(areas.Names, Is.EqualTo(new[] { "chat", "admin", "showroom" }));
            Assert.That(areas.PageAssemblies, Is.EqualTo(FrameworkPages.Assemblies));
            Assert.That(Has<ChatHandoff>(services) && Has<ShowroomDemos>(services), Is.True);
            Assert.That(Has<GuideDoor>(services) && Has<AgentWindows>(services) && Has<GuideKeeper>(services), Is.True);
            Assert.That(One<SiteFrames>(services),
                Is.EqualTo(new SiteFrames(typeof(AdminLayout), typeof(AdminLayout))));
        });
    }

    /// <summary>A library's area adds its own services, pages, admin links and account layout.</summary>
    [Test]
    public void ALibrarysArea_AddsItsServicesPagesLinksAndAccountLayout()
    {
        var services = Named(areas => areas.Admin(typeof(AdminLayout))
            .Add(new SiteArea("evals", s => s.AddSingleton<LibraryService>(), [typeof(SiteAreasTests).Assembly],
                AdminLinks: typeof(SomeLinks)))
            .Add(new SiteArea("accounts", _ => { }, [], AccountLayout: typeof(AccountLayout))));

        var areas = One<SiteAreas>(services);
        Assert.Multiple(() =>
        {
            Assert.That(areas.PageAssemblies, Does.Contain(typeof(SiteAreasTests).Assembly));
            Assert.That(areas.AdminLinks, Is.EqualTo(new[] { typeof(SomeLinks) }));
            Assert.That(Has<LibraryService>(services), Is.True);
            Assert.That(One<SiteFrames>(services),
                Is.EqualTo(new SiteFrames(typeof(AdminLayout), typeof(AccountLayout))));
        });
    }

    /// <summary>An area named twice counts once: the first one named stays, as .NET's TryAdd does.</summary>
    [Test]
    public void AnAreaNamedTwice_CountsOnce()
    {
        var services = Named(areas => areas.Admin(typeof(AdminLayout)).Admin(typeof(AccountLayout)).Chat().Chat());

        Assert.Multiple(() =>
        {
            Assert.That(One<SiteAreas>(services).Names, Is.EqualTo(new[] { "admin", "chat" }));
            Assert.That(One<SiteFrames>(services).Admin, Is.EqualTo(typeof(AdminLayout)));
            Assert.That(services.Count(d => d.ServiceType == typeof(ChatHandoff)), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A site names what its guide offers to be asked through the builder, as it names its other parts, and the
    /// guide's bar reads it.
    /// </summary>
    [Test]
    public void TheGuidesSuggestions_AreNamedThroughTheBuilder()
    {
        var services = Named(areas => areas.Suggestions("Walk me through this page", "What does it cost?"));

        Assert.That(One<AgentSuggestions>(services).Questions,
            Is.EqualTo(new[] { "Walk me through this page", "What does it cost?" }));
    }

    /// <summary>
    /// A site picks how its guide's bar opens, on a press or under the pointer, through the builder, and the bar
    /// reads it.
    /// </summary>
    [Test]
    public void HowTheBarOpens_IsNamedThroughTheBuilder()
    {
        var services = Named(areas => areas.BarOpens(BarOpens.Hover));

        Assert.That(One<BarOpening>(services).Opens, Is.EqualTo(BarOpens.Hover));
    }

    /// <summary>
    /// A site names its style by the visitor's clock through the builder, and that is registered once, however often
    /// it is named.
    /// </summary>
    [Test]
    public void AStyleByTheClock_IsNamedThroughTheBuilder_Once()
    {
        var services = Named(areas => areas.StyleByClock().StyleByClock());

        Assert.Multiple(() =>
        {
            Assert.That(services.Count(d => d.ServiceType == typeof(StyleByClock)), Is.EqualTo(1));
            Assert.That(One<StyleByClock>(services), Is.Not.Null);
        });
    }

    /// <summary>A site that doesn't name it has no style by the clock.</summary>
    [Test]
    public void WithoutTheCall_ThereIsNoStyleByTheClock() =>
        Assert.That(Has<StyleByClock>(Named(areas => areas.Chat())), Is.False);

    /// <summary>An area that carries a theme, as a theme's package adds one.</summary>
    private static SiteArea ThemeArea(string name, SiteTheme theme) => new(name, _ => { }, [], Theme: theme);

    /// <summary>
    /// The areas give back the themes in the order the site named them, leaving out the areas that carry
    /// none, and the first one named is the site's default.
    /// </summary>
    [Test]
    public void TheThemes_ComeInTheOrderNamed_AndTheFirstIsTheDefault()
    {
        var glass = new SiteTheme("glass", "Glass");
        var flat = new SiteTheme("flat", "Flat");
        var services = Named(areas => areas
            .Add(ThemeArea("theme-glass", glass))
            .Chat()
            .Add(ThemeArea("theme-flat", flat)));

        var named = One<SiteAreas>(services);

        Assert.Multiple(() =>
        {
            Assert.That(named.Themes, Is.EqualTo(new[] { glass, flat }));
            Assert.That(named.DefaultTheme, Is.EqualTo(glass));
        });
    }

    /// <summary>A site that names no theme has none, and no default.</summary>
    [Test]
    public void WithNoThemeNamed_ThereAreNoThemes_AndNoDefault()
    {
        var named = One<SiteAreas>(Named(areas => areas.Chat()));

        Assert.Multiple(() =>
        {
            Assert.That(named.Themes, Is.Empty);
            Assert.That(named.DefaultTheme, Is.Null);
        });
    }

    /// <summary>A theme's area named twice still counts once, so its theme is listed once.</summary>
    [Test]
    public void AThemesAreaNamedTwice_ListsItsThemeOnce()
    {
        var glass = new SiteTheme("glass", "Glass");
        var services = Named(areas => areas
            .Add(ThemeArea("theme-glass", glass))
            .Add(ThemeArea("theme-glass", new SiteTheme("glass", "Glass again"))));

        Assert.That(One<SiteAreas>(services).Themes, Is.EqualTo(new[] { glass }));
    }

    /// <summary>
    /// The areas' pages are told to the host through the API's contract, so the host draws a package's pages
    /// for a search engine without knowing the web: turning a package on is enough.
    /// </summary>
    [Test]
    public void TheAreasPages_AreToldToTheHost()
    {
        var services = new ServiceCollection();
        var pages = typeof(SiteAreasTests).Assembly;

        services.AddSiteAreas(areas => areas.Add(new SiteArea("pages", _ => { }, [pages])));

        Assert.That(One<SitePageAssemblies>(services).Assemblies, Is.EqualTo(new[] { pages }));
    }
}
