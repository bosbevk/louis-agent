using LouisAgent.Web.Controls.Actions;
using LouisAgent.Web.Controls.Layout;
using LouisAgent.Web.Controls.Links;

namespace LouisAgent.Web.Tests.Controls;

/// <summary>
/// The shape of a page's top and its parts: the way back as breadcrumbs, what stands under the page's lead, a grid
/// with more columns on a wide screen, and a link a page can find by name.
/// </summary>
public class PageShapeTests
{
    [Test]
    public void TheCrumbs_LinkTheWayBack_TheLastOneThePageItself()
    {
        using var ctx = new BunitContext();

        var back = ctx.Render<Crumb>(p => p.Add(crumb => crumb.Text, "Evals").Add(crumb => crumb.Href, "admin/evals"));
        var here = ctx.Render<Crumb>(p => p.Add(crumb => crumb.Text, "guide"));
        var trail = ctx.Render<Breadcrumbs>(p =>
            p.Add(crumbs => crumbs.Part, "run-crumbs").AddChildContent("<a>x</a>"));

        Assert.Multiple(() =>
        {
            Assert.That(back.Find("a.crumb").GetAttribute("href"), Is.EqualTo("admin/evals"));
            Assert.That(here.Find("span.crumb").TextContent, Is.EqualTo("guide"));
            Assert.That(trail.Find("nav.breadcrumbs").GetAttribute("aria-label"), Is.EqualTo("Breadcrumb"));
            Assert.That(trail.Find("nav").GetAttribute("data-part"), Is.EqualTo("run-crumbs"));
        });
    }

    [Test]
    public void APagesTop_HoldsWhatStandsUnderItsLead()
    {
        using var ctx = new BunitContext();

        var top = ctx.Render<PageTop>(p => p
            .Add(page => page.Title, "guide").Add(page => page.Lead, "3 of 4 passed.")
            .Add(page => page.Below, "<em>1 more than the run before</em>"));

        Assert.That(top.Find(".page-head > div").TextContent,
            Is.EqualTo("guide3 of 4 passed.1 more than the run before"));
    }

    [Test]
    public void AGrid_TakesMoreColumns_OnAWideScreen()
    {
        using var ctx = new BunitContext();

        var grid = ctx.Render<Grid>(p => p.Add(cells => cells.Columns, 2).Add(cells => cells.Wide, 4));

        Assert.That(grid.Find("div").ClassList, Does.Contain("row-cols-md-2").And.Contain("row-cols-xl-4"));
    }

    [Test]
    public void ALinkButton_CanNameItsPart()
    {
        using var ctx = new BunitContext();

        var link = ctx.Render<ActionLink>(p => p
            .Add(button => button.Text, "Next failed ›").Add(button => button.Href, "x")
            .Add(button => button.Part, "conversation-next"));

        Assert.That(link.Find("a").GetAttribute("data-part"), Is.EqualTo("conversation-next"));
    }
}
