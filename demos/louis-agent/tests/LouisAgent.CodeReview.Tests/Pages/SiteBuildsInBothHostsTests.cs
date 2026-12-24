using LouisAgent.Web.Testing.Sites;

namespace LouisAgent.CodeReview.Tests.Pages;

/// <summary>
/// The areas the code-review app names build as a website has them and as a phone app's web view has them, and a view
/// gets every service they register.
/// </summary>
public class SiteBuildsInBothHostsTests
{
    /// <summary>As the website it is.</summary>
    [Test]
    public void TheAppsAreas_BuildAsAWebsite() =>
        Assert.That(() => SiteServices.BuildForWebsite(CodeReviewAreas.Name).Dispose(), Throws.Nothing);

    /// <summary>As pages a phone app shows.</summary>
    [Test]
    public void TheAppsAreas_BuildAsAWebView() =>
        Assert.That(() => SiteServices.BuildForWebView(CodeReviewAreas.Name).Dispose(), Throws.Nothing);
}
