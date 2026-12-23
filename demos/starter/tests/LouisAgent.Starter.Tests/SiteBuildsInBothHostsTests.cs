using LouisAgent.Web.Testing.Sites;

namespace LouisAgent.Starter.Tests;

/// <summary>
/// The areas the starter names build as a website has them and as an app's web view has them, and a view gets every
/// service they register.
/// </summary>
public class SiteBuildsInBothHostsTests
{
    /// <summary>As the website it is.</summary>
    [Test]
    public void TheSitesAreas_BuildAsAWebsite() =>
        Assert.That(() => SiteServices.BuildForWebsite(WebsiteAreas.Name).Dispose(), Throws.Nothing);

    /// <summary>As pages an app shows.</summary>
    [Test]
    public void TheSitesAreas_BuildAsAWebView() =>
        Assert.That(() => SiteServices.BuildForWebView(WebsiteAreas.Name).Dispose(), Throws.Nothing);
}
