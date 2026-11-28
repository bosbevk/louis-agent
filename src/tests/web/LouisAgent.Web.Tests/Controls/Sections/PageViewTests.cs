using LouisAgent.Web.Controls.Sections;

namespace LouisAgent.Web.Tests.Controls.Sections;

/// <summary>
/// A page within a page: named by its path, hidden while another shows, with its heading under a way back when it
/// has them.
/// </summary>
public class PageViewTests
{
    [Test]
    public void APage_HoldsItsWayBack_ItsHeading_AndItsWords()
    {
        using var ctx = new BunitContext();

        var page = ctx.Render<PageView>(p => p
            .Add(view => view.Path, "/rooms").Add(view => view.Shown, true).Add(view => view.Heading, "Rooms")
            .Add(view => view.Back, "<button>back</button>").Add(view => view.Class, "mock-view")
            .AddChildContent("<p>Four rooms.</p>"));

        var root = page.Find("div.page-view");
        Assert.Multiple(() =>
        {
            Assert.That(root.ClassList, Does.Contain("mock-view"));
            Assert.That(root.GetAttribute("data-page"), Is.EqualTo("/rooms"));
            Assert.That(root.HasAttribute("hidden"), Is.False);
            Assert.That(root.Children.Select(child => child.TagName), Is.EqualTo(new[] { "BUTTON", "H2", "P" }));
            Assert.That(root.QuerySelector("h2.page-view-heading")!.TextContent, Is.EqualTo("Rooms"));
        });
    }

    [Test]
    public void APageNotShown_IsHidden_AndAPlainOneHasNoHeading()
    {
        using var ctx = new BunitContext();

        var page = ctx.Render<PageView>(p => p.Add(view => view.Path, "/").Add(view => view.Shown, false));

        Assert.Multiple(() =>
        {
            Assert.That(page.Find(".page-view").HasAttribute("hidden"), Is.True);
            Assert.That(page.FindAll("h2"), Is.Empty);
        });
    }
}
