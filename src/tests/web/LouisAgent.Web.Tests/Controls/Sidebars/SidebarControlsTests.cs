using LouisAgent.Web.Controls.Sidebars;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Sidebars;

/// <summary>
/// A sidebar's frame and parts: Bootstrap's offcanvas below its breakpoint, with its brand and two ways to close; its
/// buttons, a group's heading, and a part that folds open with how many it holds.
/// </summary>
public class SidebarControlsTests
{
    /// <summary>Text as content.</summary>
    private static RenderFragment Words(string words) => builder => builder.AddContent(0, words);

    [Test]
    public void TheFrame_IsAnOffcanvas_WithItsBrand_ItsMiddle_AndItsFoot()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<Sidebar>(p => p
            .Add(side => side.Id, "sidebar").Add(side => side.Label, "Chats").Add(side => side.Brand, Words("Brand"))
            .Add(side => side.BrandTitle, "Home").Add(side => side.HideTitle, "Hide")
            .Add(side => side.CloseTitle, "Close").Add(side => side.ChildContent, Words("middle"))
            .Add(side => side.Footer, Words("foot")));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("aside#sidebar").ClassName, Is.EqualTo("sidebar offcanvas-lg offcanvas-start"));
            Assert.That(cut.Find(".sidebar-top a.brand").GetAttribute("title"), Is.EqualTo("Home"));
            Assert.That(cut.Find(".sidebar-top button[aria-label=Close]").GetAttribute("data-bs-target"),
                Is.EqualTo("#sidebar"));
            Assert.That(cut.Find("aside").TextContent, Does.Contain("middle"));
            Assert.That(cut.Find(".side-footer").TextContent, Is.EqualTo("foot"));
        });
    }

    [TestCase(SideButtonKind.Main, "side-main")]
    [TestCase(SideButtonKind.Search, "side-search")]
    [TestCase(SideButtonKind.Quiet, "side-link side-link-quiet")]
    public void AButton_TakesItsKindsLook(SideButtonKind kind, string classes)
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<SideButton>(p => p
            .Add(button => button.Text, "New chat").Add(button => button.Kind, kind));

        Assert.That(cut.Find("button").ClassName, Is.EqualTo(classes));
    }

    [Test]
    public void AHeading_HoldsItsAction_AndADisclosure_ItsCount()
    {
        using var ctx = new BunitContext();

        var heading = ctx.Render<SideLabel>(p => p
            .Add(label => label.Text, "Projects").Add(label => label.Action, Words("+")));
        var folded = ctx.Render<Disclosure>(p => p
            .Add(part => part.Name, "side-archive").Add(part => part.Summary, "Archived").Add(part => part.Count, 3)
            .Add(part => part.ChildContent, Words("chats")));

        Assert.Multiple(() =>
        {
            Assert.That(heading.Find("div").ClassName, Is.EqualTo("sidebar-label sidebar-label-row"));
            Assert.That(folded.Find("details.side-archive summary .side-count").TextContent, Is.EqualTo("3"));
            Assert.That(folded.Find("details").TextContent, Does.EndWith("chats"));
        });
    }
}
