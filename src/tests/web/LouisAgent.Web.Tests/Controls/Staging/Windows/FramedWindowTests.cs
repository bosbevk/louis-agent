using LouisAgent.Web.Controls.Staging.Windows;

namespace LouisAgent.Web.Tests.Controls.Staging.Windows;

/// <summary>
/// F134.1: on the stage a demo is shown as the thing itself, a window like a browser's. The frame is a part of its
/// own that knows nothing of demos: a bar with an address word, then whatever body it is given.
/// </summary>
public class FramedWindowTests
{
    /// <summary>A window at this address, lit or not, with one thing in it.</summary>
    private static IRenderedComponent<FramedWindow> Window(BunitContext ctx, bool lit = false) =>
        ctx.Render<FramedWindow>(parameters => parameters
            .Add(window => window.Address, "seemeeu.example")
            .Add(window => window.Lit, lit)
            .AddChildContent("<p class=\"shown\">The website</p>"));

    /// <summary>
    /// The bar holds the address word and its three dots, which are decoration. The body holds what it is given.
    /// </summary>
    [Test]
    public void TheFrame_HoldsItsAddressWord_AndItsBody()
    {
        using var ctx = new BunitContext();

        var window = Window(ctx).Find(".framed-window");

        Assert.Multiple(() =>
        {
            Assert.That(window.QuerySelector(".window-bar .window-address")!.TextContent,
                Is.EqualTo("seemeeu.example"));
            Assert.That(window.QuerySelector(".window-bar .window-dots")!.GetAttribute("aria-hidden"),
                Is.EqualTo("true"));
            Assert.That(window.QuerySelectorAll(".window-dots i"), Has.Count.EqualTo(3));
            Assert.That(window.QuerySelector(".window-body .shown")!.TextContent, Is.EqualTo("The website"));
            Assert.That(window.QuerySelector(".window-bar .shown"), Is.Null);
        });
    }

    /// <summary>A window in the light is marked so, and one that is not carries no mark.</summary>
    [TestCase(true, "framed-window is-lit")]
    [TestCase(false, "framed-window")]
    public void AWindowInTheLight_IsMarked(bool lit, string classes)
    {
        using var ctx = new BunitContext();

        Assert.That(Window(ctx, lit).Find(".framed-window").ClassName, Is.EqualTo(classes));
    }

    /// <summary>
    /// A window can hold a website of its own (F7.1, Louis's pick "Extend FramedWindow"): a head under its bar, a
    /// body that scrolls, a column beside both, a site's own classes and its own attributes.
    /// </summary>
    [Test]
    public void AWindow_CanHoldAHead_AScrollingBody_AndAColumnBeside()
    {
        using var ctx = new BunitContext();

        var window = ctx.Render<FramedWindow>(parameters => parameters
            .Add(frame => frame.Address, "seemeeu.example").Add(frame => frame.Class, "site-mock")
            .Add(frame => frame.BodyClass, "mock-page").Add(frame => frame.Scrolls, true)
            .Add(frame => frame.Head, "<header class=\"head\"></header>")
            .Add(frame => frame.Side, "<aside class=\"side\"></aside>")
            .AddUnmatched("data-site", "seemeeu.example").AddChildContent("<p>The page</p>")).Find(".framed-window");

        Assert.Multiple(() =>
        {
            Assert.That(window.ClassList, Does.Contain("site-mock"));
            Assert.That(window.GetAttribute("data-site"), Is.EqualTo("seemeeu.example"));
            Assert.That(window.Children.Select(child => child.ClassName),
                Is.EqualTo(new[] { "window-bar", "head", "window-body is-scrolling mock-page", "side" }));
        });
    }

    /// <summary>
    /// An address that loads glows and runs a line under the bar, drawn afresh each time it changes, so both play
    /// again; one that never changed does neither.
    /// </summary>
    [Test]
    public void AnAddressThatLoads_Glows_AndRunsItsLine()
    {
        using var ctx = new BunitContext();

        var still = Window(ctx);
        var loaded = ctx.Render<FramedWindow>(parameters => parameters
            .Add(frame => frame.Address, "seemeeu.example/rooms").Add(frame => frame.Loads, 2));

        Assert.Multiple(() =>
        {
            Assert.That(still.FindAll(".window-address.is-new, .window-loading"), Is.Empty);
            Assert.That(loaded.Find(".window-bar .window-address").ClassList, Does.Contain("is-new"));
            Assert.That(loaded.Find(".window-bar .window-loading").GetAttribute("aria-hidden"), Is.EqualTo("true"));
        });
    }
}
