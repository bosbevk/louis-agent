using LouisAgent.Web.Controls.Links;
using LouisAgent.Web.Controls.Menu;

namespace LouisAgent.Web.Tests.Controls.Links;

/// <summary>
/// A page's links that are not its words: a chip that opens beside the page, a named row of them, the pages before
/// and after this one, and a menu of pages under their groups with the one being read marked.
/// </summary>
public class ChipLinkTests
{
    [Test]
    public void AChip_OpensBesideThePage()
    {
        using var ctx = new BunitContext();

        var chip = ctx.Render<ChipLink>(p =>
            p.Add(link => link.Href, "https://x.test/a.md").AddChildContent("A guide"));
        var row = ctx.Render<ChipLinks>(p => p.Add(links => links.Label, "The docs").AddChildContent("<a>x</a>"));

        Assert.Multiple(() =>
        {
            Assert.That(chip.Find("a.doc-link").GetAttribute("target"), Is.EqualTo("_blank"));
            Assert.That(chip.Find("a.doc-link").GetAttribute("rel"), Is.EqualTo("noopener"));
            Assert.That(chip.Find("a.doc-link").TextContent, Is.EqualTo("A guide"));
            Assert.That(row.Find("nav.doc-links").GetAttribute("aria-label"), Is.EqualTo("The docs"));
        });
    }

    [Test]
    public void TheTurn_NamesThePagesBeforeAndAfter_EachWhereThereIsOne()
    {
        using var ctx = new BunitContext();

        var both = ctx.Render<TurnLinks>(p => p
            .Add(turn => turn.BeforeTitle, "Start").Add(turn => turn.BeforeHref, "docs/start")
            .Add(turn => turn.AfterTitle, "Packs").Add(turn => turn.AfterHref, "docs/packs")
            .Add(turn => turn.BeforeWord, "Previous").Add(turn => turn.AfterWord, "Next")
            .Add(turn => turn.Label, "Previous and next"));
        var last = ctx.Render<TurnLinks>(p => p
            .Add(turn => turn.BeforeTitle, "Start").Add(turn => turn.BeforeHref, "docs/start")
            .Add(turn => turn.BeforeWord, "Previous").Add(turn => turn.AfterWord, "Next")
            .Add(turn => turn.Label, "Previous and next"));

        Assert.Multiple(() =>
        {
            Assert.That(both.Find("nav.page-turn").GetAttribute("aria-label"), Is.EqualTo("Previous and next"));
            Assert.That(both.Find("a.page-turn-before").GetAttribute("href"), Is.EqualTo("docs/start"));
            Assert.That(both.Find("a.page-turn-after").TextContent, Is.EqualTo("NextPacks"));
            Assert.That(last.FindAll("a.page-turn-after"), Is.Empty);
        });
    }

    [Test]
    public void TheMenu_GroupsItsPages_AndMarksTheOneBeingRead()
    {
        using var ctx = new BunitContext();

        var link = ctx.Render<PageMenuLink>(p => p
            .Add(entry => entry.Text, "Packs").Add(entry => entry.Href, "docs/packs")
            .Add(entry => entry.Current, true));
        var other = ctx.Render<PageMenuLink>(p => p.Add(entry => entry.Text, "Start").Add(entry => entry.Href, "docs"));
        var group = ctx.Render<PageMenuGroup>(p => p.Add(g => g.Label, "Build").AddChildContent("<a>x</a>"));
        var menu = ctx.Render<PageMenu>(p => p.Add(m => m.Label, "Pages").AddChildContent("<div>x</div>"));

        Assert.Multiple(() =>
        {
            Assert.That(link.Find("a").GetAttribute("aria-current"), Is.EqualTo("page"));
            Assert.That(other.Find("a").HasAttribute("aria-current"), Is.False);
            Assert.That(group.Find(".docs-menu-group .docs-menu-label").TextContent, Is.EqualTo("Build"));
            Assert.That(menu.Find("nav.docs-menu").GetAttribute("aria-label"), Is.EqualTo("Pages"));
        });
    }
}
