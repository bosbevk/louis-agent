using LouisAgent.Web.Controls.Links;

namespace LouisAgent.Web.Tests.Controls.Links;

/// <summary>
/// A link in running words: its text and where it goes, in a new tab and without a referrer where asked.
/// </summary>
public class PlainLinkTests
{
    [Test]
    public void ALink_GoesWhereItSays()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<PlainLink>(p => p.Add(link => link.Text, "Apple").Add(link => link.Href, "admin/rows/a"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("a").GetAttribute("href"), Is.EqualTo("admin/rows/a"));
            Assert.That(cut.Find("a").TextContent, Is.EqualTo("Apple"));
            Assert.That(cut.Find("a").HasAttribute("target"), Is.False);
        });
    }

    [Test]
    public void ALink_CanNameItsPart()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<PlainLink>(p => p
            .Add(link => link.Text, "Follow the run").Add(link => link.Href, "runs/a")
            .Add(link => link.Part, "follow"));

        Assert.That(cut.Find("a").GetAttribute("data-part"), Is.EqualTo("follow"));
    }

    [Test]
    public void ALinkAway_OpensInANewTab_WithoutTheReferrer()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<PlainLink>(p => p
            .Add(link => link.Text, "x.test").Add(link => link.Href, "https://x.test").Add(link => link.NewTab, true));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("a").GetAttribute("target"), Is.EqualTo("_blank"));
            Assert.That(cut.Find("a").GetAttribute("rel"), Is.EqualTo("noopener noreferrer"));
        });
    }
}
