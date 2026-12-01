using LouisAgent.Composition.Web.Rendering;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Testing;
using LouisAgent.Core.Web.Browsing;
using LouisAgent.Core.Web.Rendering;
using LouisAgent.Core.Web.Rendering.Providers;

namespace LouisAgent.Core.IntegrationTests.Web.Rendering.Providers;

/// <summary>
/// The Chrome renderer on a real browser: a page comes back as the text the browser shows, from the address it ended
/// on.
/// </summary>
[Category("Integration")]
public class ChromePageRendererIntegrationTests
{
    /// <summary>A real page is read as a person's browser would show it.</summary>
    [Test, Category("Live")]
    public async Task APage_IsReadAsTheBrowserShowsIt()
    {
        string url = Outside.Stack("BROWSER_URL", "browser to render with");
        var renderer = new ChromePageRenderer(new ChromeWebBrowser(new Uri(url!), new WebLimits()));

        var page = await renderer.RenderAsync(new Uri("https://example.com/"));

        Assert.That(page.Text, Does.Contain("Example Domain"));
        Assert.That(page.Url, Does.StartWith("https://example.com"));
    }
}
