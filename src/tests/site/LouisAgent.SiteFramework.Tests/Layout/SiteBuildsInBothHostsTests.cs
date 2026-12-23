using LouisAgent.Web.Testing.Sites;

namespace LouisAgent.SiteFramework.Tests.Layout;

/// <summary>
/// The areas the framework's own site names build as a website has them and as an app's web view has them, and a view
/// gets every service they register.
/// </summary>
public class SiteBuildsInBothHostsTests
{
    /// <summary>As the website it is.</summary>
    [Test]
    public void TheSitesAreas_BuildAsAWebsite() =>
        Assert.That(() => SiteServices.BuildForWebsite(FrameworkAreas.Name).Dispose(), Throws.Nothing);

    /// <summary>As pages an app shows.</summary>
    [Test]
    public void TheSitesAreas_BuildAsAWebView() =>
        Assert.That(() => SiteServices.BuildForWebView(FrameworkAreas.Name).Dispose(), Throws.Nothing);
}
