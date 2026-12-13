using LouisAgent.Web.Components.Areas;
using LouisAgent.Web.Testing.Sites;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Site.Tests.Layout;

/// <summary>
/// louis-agent.dev's page opens in the look its areas give, the default theme they name, the default style and the
/// visitor's clock, written on its &lt;html&gt; before any script runs.
/// </summary>
public class IndexLookTests
{
    /// <summary>What the page writes is what the site's areas say.</summary>
    [Test]
    public void ThePage_WritesTheLookTheAreasGive() =>
        Assert.That(IndexLook.Of(SiteProject.FindFolder("LouisAgent.Site")),
            Is.EqualTo(IndexLook.For(LouisAgentDevAreas.Name)));

    /// <summary>
    /// The site's style follows the visitor's clock, so a first visit opens at night in the evening and at dusk by
    /// day, until the visitor picks a style.
    /// </summary>
    [Test]
    public void TheSitesStyle_FollowsTheVisitorsClock() =>
        Assert.That(IndexLook.For(LouisAgentDevAreas.Name).ByClock, Is.True);

    /// <summary>
    /// The site offers the framework's three themes, After hours first, so After hours is what a first visit gets,
    /// then glass, then flat, which a visitor picks on the switch.
    /// </summary>
    [Test]
    public void TheSite_OffersAfterHoursThenGlassThenFlat()
    {
        var areas = new ServiceCollection().AddSiteAreas(LouisAgentDevAreas.Name).BuildServiceProvider()
            .GetRequiredService<SiteAreas>();

        Assert.That(areas.Themes.Select(theme => theme.Id), Is.EqualTo(new[] { "after-hours", "glass", "flat" }));
    }
}
