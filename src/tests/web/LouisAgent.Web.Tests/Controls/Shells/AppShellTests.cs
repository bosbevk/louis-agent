using LouisAgent.Web.Controls.Shells;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Tests.Controls.Shells;

/// <summary>
/// An app's whole frame: the phone's bar that opens the sidebar, the sidebar with its resizer, the main column, what
/// lies over the page, and the side panel; the tab that opens that panel on a narrower screen; and where the message
/// box sits, centred while the chat is empty.
/// </summary>
public class AppShellTests
{
    /// <summary>Text as content.</summary>
    private static RenderFragment Words(string words) => builder => builder.AddContent(0, words);

    [Test]
    public void TheFrame_LaysOutItsParts_InTheirPlaces()
    {
        using var ctx = new BunitContext();
        int newOnes = 0;

        var cut = ctx.Render<AppShell>(p => p
            .Add(app => app.MenuLabel, "Open the menu").Add(app => app.NewLabel, "New chat")
            .Add(app => app.OnNew, () => newOnes++).Add(app => app.Logo, Words("Logo"))
            .Add(app => app.ResizeTitle, "Resize").Add(app => app.Sidebar, Words("side"))
            .Add(app => app.ChildContent, Words("main")).Add(app => app.Overlays, Words("over"))
            .Add(app => app.PanelId, "work").Add(app => app.PanelLabel, "Work").Add(app => app.Panel, Words("panel")));
        cut.Find(".topbar button[aria-label='New chat']").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".topbar button[data-bs-toggle=offcanvas]").GetAttribute("data-bs-target"),
                Is.EqualTo("#sidebar"));
            Assert.That(cut.Find(".topbar .brand").TextContent, Is.EqualTo("Logo"));
            Assert.That(cut.Find(".app").TextContent, Does.Contain("side").And.Contain("over"));
            Assert.That(cut.Find(".resizer").GetAttribute("title"), Is.EqualTo("Resize"));
            Assert.That(cut.Find("main.conversation").TextContent, Is.EqualTo("main"));
            Assert.That(cut.Find("aside#work").ClassName, Is.EqualTo("work offcanvas-xl offcanvas-end"));
            Assert.That(newOnes, Is.EqualTo(1));
        });
    }

    [Test]
    public void TheTab_OpensThePanel_AndTheDock_CentresWhileEmpty()
    {
        using var ctx = new BunitContext();

        var tab = ctx.Render<PanelTab>(p => p
            .Add(open => open.Text, "Work").Add(open => open.Title, "Show the work").Add(open => open.Panel, "work"));
        var dock = ctx.Render<ComposerDock>(p => p
            .Add(at => at.Centred, true).Add(at => at.ChildContent, Words("box")));

        Assert.Multiple(() =>
        {
            Assert.That(tab.Find("button").GetAttribute("data-bs-target"), Is.EqualTo("#work"));
            Assert.That(dock.Find(".empty > .composer.composer-centred").TextContent, Is.EqualTo("box"));
        });
    }
}
