using LouisAgent.Site.Content.Now;
using LouisAgent.Site.Content.Now.Parts;
using LouisAgent.Site.Pages.About;
using LouisAgent.Web.Controls.Site.Addresses;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Site.Tests.Pages.About;

/// <summary>
/// The work going on behind the site, at <c>/now</c>: the page asks its own host for the report and draws it on the
/// framework's now board with when it was read; when the host can't answer, it says the work couldn't be fetched,
/// links the records on GitHub and draws no board, so a report is never made up.
/// </summary>
public class NowPageTests
{
    /// <summary>
    /// The page opens with its heading, asks its host for the report, and draws it: the busy tiles, the shipped days,
    /// and the line that says when it was read.
    /// </summary>
    [Test]
    public void ThePage_DrawsTheReport_ItsHostServes()
    {
        using var ctx = SitePageContext.Create();
        var host = SampleNow.Serving();
        ctx.Services.AddSingleton(SampleNow.Browser(host));

        var cut = ctx.Render<NowPage>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".now-board"), Has.Count.EqualTo(1)));
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent.Trim(), Is.EqualTo(NowPageWords.Words[NowPagePart.Title]));
            Assert.That(cut.Find(".now-busy h2").TextContent, Is.EqualTo("What we're working on"),
                "the board says the site's words");
            Assert.That(cut.FindAll(".now-busy article"), Has.Count.EqualTo(4));
            Assert.That(cut.FindAll(".now-shipped .timeline-entry"), Has.Count.EqualTo(2));
            Assert.That(cut.Markup, Does.Contain(NowPageWords.SayReadAt(SampleNow.ReadAt, TimeZoneInfo.Local)));
            Assert.That(host.Requests.Select(request => request.Url),
                Is.EqualTo(new[] { "http://localhost/v1/site/now" }));
        });
    }

    /// <summary>
    /// With the report drawn, every section is still a named area, and each part of the board is a place with its own
    /// address under the page's, so a link or the guide opens the page on what was just finished.
    /// </summary>
    [Test]
    public void WithTheReport_EachPartOfTheBoard_HasItsOwnAddress()
    {
        using var ctx = SitePageContext.Create();
        ctx.Services.AddSingleton(SampleNow.Browser(SampleNow.Serving()));
        var addresses = SiteAddresses.From("home", typeof(NowPage).Assembly);

        var cut = ctx.Render<NowPage>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".now-board"), Has.Count.EqualTo(1)));
        var ids = cut.FindAll("section:not([role=dialog])").Select(section => section.GetAttribute("id") ?? "")
            .ToList();
        Assert.Multiple(() =>
        {
            Assert.That(ids, Is.EqualTo(new[] { "top", "busy", "shipped", "ahead" }));
            Assert.That(ids.Skip(1).Select(id => addresses.Address("/now", id)),
                Is.EqualTo(new[] { "/now/busy", "/now/shipped", "/now/ahead" }));
            Assert.That(addresses.Read("/now/shipped"), Is.EqualTo(new SiteAddress("/now", "shipped")));
        });
    }

    /// <summary>
    /// A refusal from the host says the work couldn't be fetched, links the work log and the TODO on GitHub, and
    /// draws no board.
    /// </summary>
    [Test]
    public void ARefusal_SaysTheWorkCouldNotBeFetched_AndDrawsNoBoard()
    {
        using var ctx = SitePageContext.Create();
        ctx.Services.AddSingleton(SampleNow.Browser(SampleNow.Refusing()));

        var cut = ctx.Render<NowPage>();

        cut.WaitForAssertion(() =>
            Assert.That(cut.Markup, Does.Contain(NowPageWords.Words[NowPagePart.Unreachable])));
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".now-board"), Is.Empty);
            Assert.That(cut.FindAll("a.doc-link").Select(link => link.GetAttribute("href")), Is.EqualTo(new[]
            {
                "https://github.com/bosbevk/louis-agent/blob/main/src/docs/work-log.md",
                "https://github.com/bosbevk/louis-agent/blob/main/TODO.md"
            }));
        });
    }

    /// <summary>
    /// Drawn on the server, whose client has no address to ask, the page asks nothing and draws its heading with no
    /// board and no failure, so a search engine reads the page's words.
    /// </summary>
    [Test]
    public void OnTheServer_ItAsksNothing_AndSaysNoFailure()
    {
        using var ctx = SitePageContext.Create();
        var host = SampleNow.Serving();
        ctx.Services.AddSingleton(new HttpClient(host));

        var cut = ctx.Render<NowPage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("h1").Select(heading => heading.TextContent.Trim()),
                Is.EqualTo(new[] { NowPageWords.Words[NowPagePart.Title] }));
            Assert.That(cut.FindAll(".now-board"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain(NowPageWords.Words[NowPagePart.Unreachable]));
            Assert.That(cut.Markup, Does.Contain(NowPageWords.Words[NowPagePart.Waiting]));
            Assert.That(host.Requests, Is.Empty);
        });
    }
}
