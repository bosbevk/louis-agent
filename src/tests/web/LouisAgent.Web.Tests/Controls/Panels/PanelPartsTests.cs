using LouisAgent.Web.Controls.Panels;

namespace LouisAgent.Web.Tests.Controls.Panels;

/// <summary>
/// A side panel's parts: its head with a count and its two ways to close, what it says while empty, and the pages a
/// chat used, each opening in a new tab.
/// </summary>
public class PanelPartsTests
{
    [Test]
    public void TheHead_HasItsTitle_ItsCount_AndItsTwoWaysToClose()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<PanelHead>(p => p
            .Add(head => head.Title, "Work").Add(head => head.Count, 2)
            .Add(head => head.HideTitle, "Hide").Add(head => head.CloseTitle, "Close")
            .Add(head => head.Offcanvas, "work"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".work-title").TextContent, Is.EqualTo("Work"));
            Assert.That(cut.Find(".work-count").TextContent, Is.EqualTo("2"));
            Assert.That(cut.Find("button[title=Hide]").ClassList, Does.Contain("d-xl-inline-grid"));
            Assert.That(cut.Find("button[aria-label=Close]").GetAttribute("data-bs-target"), Is.EqualTo("#work"));
        });
    }

    [Test]
    public void AnEmptyPanel_SaysWhatWillComeThere()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<EmptyState>(p => p
            .Add(empty => empty.Picture, "e.svg").Add(empty => empty.Title, "No work yet")
            .Add(empty => empty.Text, "It shows here."));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".work-empty img").GetAttribute("src"), Is.EqualTo("e.svg"));
            Assert.That(cut.Find(".work-empty strong").TextContent, Is.EqualTo("No work yet"));
            Assert.That(cut.Find(".work-empty p").TextContent, Is.EqualTo("It shows here."));
        });
    }

    [Test]
    public void TheFoot_SetsItsFiguresSideBySide_EachCountingUp()
    {
        using var ctx = new BunitContext();
        IReadOnlyList<FootFigure> figures = [new("This chat", "R0.10", "3 requests"), new("Subagents", "R0.04", null)];

        var cut = ctx.Render<PanelFoot>(p => p.Add(foot => foot.Figures, figures));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".work-foot strong").Select(value => value.GetAttribute("data-count")),
                Is.EqualTo(new[] { "R0.10", "R0.04" }));
            Assert.That(cut.Find(".work-foot span").GetAttribute("title"), Is.EqualTo("3 requests"));
        });
    }

    [Test]
    public void EachSource_OpensInANewTab_WithItsSitesLetter()
    {
        using var ctx = new BunitContext();
        IReadOnlyList<SourceLink> sources = [new("Bread prices", "https://shop.test/bread", "shop.test", "S")];

        var cut = ctx.Render<SourceList>(p => p.Add(list => list.Title, "Sources").Add(list => list.Sources, sources));

        var link = cut.Find(".work-source");
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".work-sources").TextContent, Does.Contain("Sources").And.Contain("1"));
            Assert.That(link.GetAttribute("href"), Is.EqualTo("https://shop.test/bread"));
            Assert.That(link.GetAttribute("target"), Is.EqualTo("_blank"));
            Assert.That(link.GetAttribute("rel"), Is.EqualTo("noopener noreferrer"));
            Assert.That(link.QuerySelector(".source-dot")!.TextContent, Is.EqualTo("S"));
            Assert.That(link.QuerySelector("small")!.TextContent, Is.EqualTo("shop.test"));
        });
    }
}
