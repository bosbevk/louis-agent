using LouisAgent.Web.Controls.Site.Footer;

namespace LouisAgent.Web.Tests.Controls.Site.Footer;

/// <summary>
/// A site's footer is lines of words and links: a line, a spaced row of links with the site's own look, and a link
/// that opens another site beside this one.
/// </summary>
public class FooterLineTests
{
    [Test]
    public void ALine_HoldsItsWords_AndARowOfLinksIsSpaced()
    {
        using var ctx = new BunitContext();

        var line = ctx.Render<FooterLine>(p => p.AddChildContent("all rights reserved"));
        var row = ctx.Render<FooterLine>(p => p
            .Add(footer => footer.Links, true).Add(footer => footer.Class, "framework-footer-links")
            .AddChildContent("<a>GitHub</a>"));

        Assert.Multiple(() =>
        {
            Assert.That(line.Find("span.footer-line").TextContent, Is.EqualTo("all rights reserved"));
            Assert.That(row.Find("span").ClassList,
                Does.Contain("framework-footer-links").And.Contain("d-flex").And.Contain("gap-4"));
        });
    }

    [Test]
    public void ALinkAway_OpensBesideThePage_AndOneHereDoesNot()
    {
        using var ctx = new BunitContext();

        var away = ctx.Render<FooterLink>(p => p
            .Add(link => link.Href, "https://github.com/x").Add(link => link.Away, true).AddChildContent("GitHub"));
        var here = ctx.Render<FooterLink>(p => p.Add(link => link.Href, "/privacy").AddChildContent("Privacy"));

        Assert.Multiple(() =>
        {
            Assert.That(away.Find("a.footer-link").GetAttribute("target"), Is.EqualTo("_blank"));
            Assert.That(away.Find("a").GetAttribute("rel"), Is.EqualTo("noopener"));
            Assert.That(here.Find("a.footer-link").HasAttribute("target"), Is.False);
            Assert.That(here.Find("a").TextContent, Is.EqualTo("Privacy"));
        });
    }
}
