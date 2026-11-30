using LouisAgent.Web.Controls.Hero;
using LouisAgent.Web.Testing;
using LouisAgent.Web.Testing.Styles.Sheets;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Hero;

/// <summary>
/// A shop's lit window is the framework's: the sign over it, the pane, the quiet note under it and the site's class
/// are fixed here, and the page fills what stands inside the window.
/// </summary>
public class ShopWindowTests
{
    /// <summary>The sign stands over the pane, the page's content is inside it, and the note comes last.</summary>
    [Test]
    public void TheSign_StandsOverThePane_WithTheSlotInside_AndTheNoteUnder()
    {
        using var ctx = new BunitContext();

        var cut = Render(ctx, note: "Press the light to ask.");

        var window = cut.Find(".shop-window");
        Assert.Multiple(() =>
        {
            Assert.That(window.Children.Select(child => child.ClassList.First()),
                Is.EqualTo(new[] { "shop-window-sign", "shop-window-pane", "shop-window-note" }));
            Assert.That(cut.Find(".shop-window-sign").TextContent, Is.EqualTo("The guesthouse"));
            Assert.That(cut.Find(".shop-window-pane .guest").TextContent, Is.EqualTo("Ask me"));
            Assert.That(cut.Find(".shop-window-note").TextContent, Is.EqualTo("Press the light to ask."));
        });
    }

    /// <summary>
    /// A screen reader hears the window by its label, and the site's class stands beside the window's own.
    /// </summary>
    [Test]
    public void TheWindow_IsAGroupByItsLabel_AndWearsTheSitesClass()
    {
        using var ctx = new BunitContext();

        var cut = Render(ctx, note: null);

        var window = cut.Find(".shop-window");
        Assert.Multiple(() =>
        {
            Assert.That(window.GetAttribute("role"), Is.EqualTo("group"));
            Assert.That(window.GetAttribute("aria-label"), Is.EqualTo("The guide, in the guesthouse's window"));
            Assert.That(window.ClassList, Does.Contain("landing-window"));
        });
    }

    /// <summary>With no note, nothing stands under the window.</summary>
    [Test]
    public void WithNoNote_NothingStandsUnderTheWindow()
    {
        using var ctx = new BunitContext();

        var cut = Render(ctx, note: null);

        Assert.That(cut.FindAll(".shop-window-note"), Is.Empty);
    }

    /// <summary>The window's markup matches its golden file.</summary>
    [Test]
    public void TheShopWindow_MatchesTheGoldenFile()
    {
        using var ctx = new BunitContext();

        var cut = Render(ctx, note: "Press the light to ask.");

        Snapshots.Match("Controls/Hero/ShopWindow.html", cut.Markup);
    }

    /// <summary>
    /// The sign over the window wears the theme's own colours for a sign, its plate and its words (Louis's pick "A new
    /// --web-sign name"), so After hours can hang a deep violet plate while glass and flat keep a label's look.
    /// </summary>
    [Test]
    public void TheSign_WearsTheThemesColoursForASign()
    {
        string sheet = FoldedSheet.Read("src/web/LouisAgent.Web/Controls/Hero/ShopWindow.razor.scss");
        string marks = FoldedSheet.Read("src/web/LouisAgent.Web/Styles/web/tools/surface/_marks.scss");
        string rule = FoldedSheet.Mixin(sheet, ".shop-window-sign {");
        string tool = FoldedSheet.Mixin(marks, "@mixin sign() {");

        Assert.Multiple(() =>
        {
            Assert.That(rule, Does.Contain("@include surface.sign();"));
            Assert.That(tool, Does.Contain("color: var(--web-sign-ink);"));
            Assert.That(tool, Does.Contain("background: var(--web-sign-fill);"));
        });
    }

    /// <summary>The guesthouse's window, with a guest's line inside it and the note given.</summary>
    private static IRenderedComponent<ShopWindow> Render(BunitContext ctx, string? note)
    {
        RenderFragment inside = builder => builder.AddMarkupContent(0, "<p class=\"guest\">Ask me</p>");
        return ctx.Render<ShopWindow>(parameters => parameters
            .Add(window => window.Sign, "The guesthouse")
            .Add(window => window.Label, "The guide, in the guesthouse's window")
            .Add(window => window.Note, note)
            .Add(window => window.Class, "landing-window")
            .Add(window => window.ChildContent, inside));
    }
}
