using LouisAgent.Site.Content.Now;
using LouisAgent.Site.Content.Now.Parts;
using LouisAgent.Site.Pages.About;
using LouisAgent.Web.Controls.Now;
using LouisAgent.Web.Controls.Now.Parts;
using LouisAgent.Web.Controls.Site.Addresses;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Site.Tests.Pages.About;

/// <summary>
/// The work going on behind the site, at <c>/now</c>: the page's heading, then the framework's live now board in the
/// site's words, its parts at addresses under the page's own; when the host can't answer, the site's words say the
/// work couldn't be fetched and its links lead to the records on GitHub. How the board reads, waits and draws is the
/// framework's own test.
/// </summary>
public class NowPageTests
{
    /// <summary>
    /// The page opens with its heading, says when the work was read in its own words, and the board speaks the site's.
    /// </summary>
    [Test]
    public void ThePage_DrawsTheReport_InTheSitesWords()
    {
        using var ctx = SitePageContext.Create();
        ctx.Services.AddSingleton(SampleNow.Browser(SampleNow.Serving()));

        var cut = ctx.Render<NowPage>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".now-board"), Has.Count.EqualTo(1)));
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent.Trim(), Is.EqualTo(NowPageWords.Words[NowPagePart.Title]));
            Assert.That(cut.Find(".now-busy h2").TextContent,
                Is.EqualTo("What we're working on, The engine and the API, expected around 2026-12-21"),
                "the board says the site's words");
            Assert.That(cut.Markup,
                Does.Contain(LiveNowWords.SayReadAt(NowPageWords.Reading, SampleNow.ReadAt, TimeZoneInfo.Local)));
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
    /// A refusal from the host says the work couldn't be fetched, in the site's words, and links the work log and the
    /// TODO on GitHub.
    /// </summary>
    [Test]
    public void ARefusal_SaysTheWorkCouldNotBeFetched_AndLinksTheRecords()
    {
        using var ctx = SitePageContext.Create();
        ctx.Services.AddSingleton(SampleNow.Browser(SampleNow.Refusing()));

        var cut = ctx.Render<NowPage>();

        cut.WaitForAssertion(() =>
            Assert.That(cut.Markup, Does.Contain(NowPageWords.Reading[LiveNowPart.Unreachable])));
        Assert.That(cut.FindAll("a.doc-link").Select(link => link.GetAttribute("href")), Is.EqualTo(new[]
        {
            "https://github.com/bosbevk/louis-agent/blob/main/src/docs/work-log.md",
            "https://github.com/bosbevk/louis-agent/blob/main/TODO.md"
        }));
    }

    /// <summary>
    /// Drawn on the server, whose client has no address to ask, the page draws its one heading and says, in its words,
    /// that it is fetching, so a search engine reads the page's words.
    /// </summary>
    [Test]
    public void OnTheServer_ItDrawsItsHeading_AndSaysItIsFetching()
    {
        using var ctx = SitePageContext.Create();
        ctx.Services.AddSingleton(new HttpClient(SampleNow.Serving()));

        var cut = ctx.Render<NowPage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("h1").Select(heading => heading.TextContent.Trim()),
                Is.EqualTo(new[] { NowPageWords.Words[NowPagePart.Title] }));
            Assert.That(cut.Markup, Does.Contain(NowPageWords.Reading[LiveNowPart.Waiting]));
        });
    }
}
