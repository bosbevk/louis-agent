using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Components.Areas.Themes;
using LouisAgent.Web.Themes.AfterHours;
using LouisAgent.Web.Themes.Flat;
using LouisAgent.Web.Themes.Glass;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Themes.Tests.AfterHours;

/// <summary>
/// F185.1: a site wears the After hours theme by naming it among its areas, and its areas then list it, once,
/// however often it is named.
/// </summary>
public class AfterHoursThemeTests
{
    /// <summary>The areas a site names.</summary>
    private static SiteAreas Named(Action<SiteAreasBuilder> name) =>
        new ServiceCollection().AddSiteAreas(name).BuildServiceProvider().GetRequiredService<SiteAreas>();

    /// <summary>Naming After hours lists one theme, by its id and its name.</summary>
    [Test]
    public void NamingAfterHours_ListsTheAfterHoursTheme()
    {
        var themes = Named(areas => areas.AfterHours()).Themes;

        Assert.That(themes, Is.EqualTo(new[] { new SiteTheme("after-hours", "After hours") }));
    }

    /// <summary>Naming After hours twice still lists it once, as any area named twice counts once.</summary>
    [Test]
    public void NamingAfterHoursTwice_ListsItOnce() =>
        Assert.That(Named(areas => areas.AfterHours().AfterHours()).Themes, Has.Count.EqualTo(1));

    /// <summary>A site that names glass, flat and then After hours lists all three in that order.</summary>
    [Test]
    public void GlassThenFlatThenAfterHours_ListsAllThree_InThatOrder() =>
        Assert.That(Named(areas => areas.Glass().Flat().AfterHours()).Themes.Select(theme => theme.Id),
            Is.EqualTo(new[] { "glass", "flat", "after-hours" }));
}
