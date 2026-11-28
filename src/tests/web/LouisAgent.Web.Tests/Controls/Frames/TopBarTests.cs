using LouisAgent.Web.Controls.Frames;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Frames;

/// <summary>
/// A page's bar on a wide screen: a press that shows the hidden sidebar, its heading and its actions, and a side
/// panel's two toggles, one for a wide screen and Bootstrap's offcanvas on a narrower one; and a title in it.
/// </summary>
public class TopBarTests
{
    /// <summary>Text as content.</summary>
    private static RenderFragment Words(string words) => builder => builder.AddContent(0, words);

    [Test]
    public void TheBar_HoldsItsHeading_ItsActions_AndItsPanelsToggles()
    {
        using var ctx = new BunitContext();
        int toggled = 0;

        var cut = ctx.Render<TopBar>(p => p
            .Add(bar => bar.ShowSidebarTitle, "Show the sidebar").Add(bar => bar.Heading, Words("A chat"))
            .Add(bar => bar.Actions, Words("menus")).Add(bar => bar.PanelText, "Work")
            .Add(bar => bar.PanelIcon, "pulse")
            .Add(bar => bar.PanelTitle, "Show or hide").Add(bar => bar.Panel, "work")
            .Add(bar => bar.OnTogglePanel, () => toggled++));
        cut.Find(".top-bar-toggle").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("header").ClassName, Is.EqualTo("top-bar d-none d-lg-flex"));
            Assert.That(cut.Find(".top-bar-open").GetAttribute("aria-label"), Is.EqualTo("Show the sidebar"));
            Assert.That(cut.Find(".top-bar-heading").TextContent, Is.EqualTo("A chat"));
            Assert.That(cut.Find(".top-bar-actions").TextContent, Does.EndWith("menus"));
            Assert.That(cut.Find("button[data-bs-toggle=offcanvas]").GetAttribute("data-bs-target"),
                Is.EqualTo("#work"));
            Assert.That(toggled, Is.EqualTo(1));
        });
    }

    [Test]
    public void ATitle_IsCutShort_WithItsWholeOnAHover_AndQuietWhenAPlaceholder()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<BarTitle>(p => p.Add(title => title.Text, "New chat").Add(title => title.Quiet, true));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("span").ClassName, Is.EqualTo("top-bar-title muted"));
            Assert.That(cut.Find("span").GetAttribute("title"), Is.EqualTo("New chat"));
        });
    }
}
