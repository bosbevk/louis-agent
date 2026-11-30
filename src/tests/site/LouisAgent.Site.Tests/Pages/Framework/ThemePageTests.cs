using LouisAgent.Site.Pages.Framework;
using LouisAgent.Web.Controls.Site.Guide;
using LouisAgent.Web.Controls.Site.Meta;

namespace LouisAgent.Site.Tests.Pages.Framework;

/// <summary>
/// The theme's page (Louis, 2026-11-18: "move only this to a theme page on the menu ... and rewrite the page"): it
/// speaks to an owner about their own website, and holds the framework's guide, where every control works.
/// </summary>
public class ThemePageTests
{
    /// <summary>Its heading and description speak of your website, and the guide stands under them.</summary>
    [Test]
    public void ThePage_ShowsEveryPartOfYourWebsite_Working()
    {
        using var ctx = SitePageContext.Create();

        var cut = ctx.Render<ThemePage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1.chrome").TextContent, Is.EqualTo("Every part of your website, working."));
            Assert.That(cut.FindComponent<PageHead>().Instance.Description, Does.StartWith("Every button, switch and card"));
            Assert.That(cut.FindComponents<ThemeGuide>(), Has.Count.EqualTo(1));
        });
    }

    /// <summary>
    /// The agent's mark in its four states is shown here, beside the looks (F185.3, Louis's pick 6, "On the theme
    /// page, beside the looks"), now that the landing's hero no longer draws it.
    /// </summary>
    [Test]
    public void ThePage_ShowsTheMarksFourStates()
    {
        using var ctx = SitePageContext.Create();

        var cut = ctx.Render<ThemePage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".mark-states .orb"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(".mark-states .mark-steps button"), Has.Count.EqualTo(4));
        });
    }
}
