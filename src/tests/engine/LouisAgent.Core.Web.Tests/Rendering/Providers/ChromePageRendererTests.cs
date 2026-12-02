using LouisAgent.Abstractions.Web.Rendering;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Testing;
using LouisAgent.Core.Web.Browsing;
using LouisAgent.Core.Web.Rendering;
using LouisAgent.Core.Web.Rendering.Providers;

namespace LouisAgent.Core.Web.Tests.Rendering.Providers;

/// <summary>
/// The Chrome renderer reads a page's text through the guarded browser, where the guards and their tests live. What
/// is the renderer's own: a page comes back as text, and the browser's errors come back as the renderer's
/// (<see cref="PageRenderException"/>), so ReadRenderedPage's answers don't change.
/// </summary>
public class ChromePageRendererTests
{
    /// <summary>A browser that doesn't answer is the renderer's failure, naming the address.</summary>
    [Test]
    public void ABrowserThatDoesntAnswer_IsAPageRenderException_SayingSo()
    {
        var renderer = new ChromePageRenderer(new ChromeWebBrowser(new Uri("http://127.0.0.1:1"), new WebLimits()));

        Assert.That(renderer.Name, Is.EqualTo("Chrome"));
        Assert.That(() => renderer.RenderAsync(new Uri("https://example.com/")),
            Throws.TypeOf<PageRenderException>().With.Message.Contains("127.0.0.1:1"));
    }
}
