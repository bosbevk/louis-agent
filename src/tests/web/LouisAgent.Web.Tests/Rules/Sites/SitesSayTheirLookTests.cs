using LouisAgent.Choices;
using LouisAgent.Web.Components.Areas.Themes;
using LouisAgent.Web.Testing.Sites;

namespace LouisAgent.Web.Tests.Rules.Sites;

/// <summary>
/// Every site's page opens in the default style, written on its <c>&lt;html&gt;</c> before any script runs, so a
/// first visit is light whatever the device says, and a page that runs no script sees light even on a site whose
/// style follows the visitor's clock, since only the first paint reads the clock. The theme it writes, and whether
/// it follows the clock, are each site's own test's to hold, since only a site's tests can call its areas.
/// </summary>
public class SitesSayTheirLookTests
{
    /// <summary>The sites whose page is a static <c>index.html</c>.</summary>
    private static IEnumerable<string> Sites() =>
        FrameworkWebSites.Folders().Where(site => File.Exists(Path.Combine(site, "wwwroot", "index.html")));

    /// <summary>Every site's page writes the default style.</summary>
    [Test]
    public void EverySitesPage_WritesTheDefaultStyle()
    {
        var sites = Sites().ToList();
        Assert.That(sites, Has.Count.GreaterThanOrEqualTo(4), "the sites were found");

        var astray = sites
            .Where(site => IndexLook.Of(site).Style != SiteLook.DefaultStyle.Wire())
            .Select(FrameworkWebSites.NameOf);

        Assert.That(astray, Is.Empty);
    }
}
