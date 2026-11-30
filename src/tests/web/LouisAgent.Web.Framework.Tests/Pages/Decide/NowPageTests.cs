using LouisAgent.Web.Controls.Now;
using LouisAgent.Web.Controls.Now.Parts;
using LouisAgent.Web.Controls.Site.Addresses;
using LouisAgent.Web.Docs;
using LouisAgent.Web.Docs.Contents;
using LouisAgent.Web.Framework.Content.Now;
using LouisAgent.Web.Framework.Content.Now.Parts;
using LouisAgent.Web.Framework.Pages.Decide;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Framework.Tests.Pages.Decide;

/// <summary>
/// What we are building, at <c>/now</c>: the page's heading, then the framework's live now board in the page's words,
/// its parts at addresses under the page's own; when the host can't answer, the page's words say GitHub couldn't be
/// reached and its links lead to the docs there. How the board reads, waits and draws is the board's own test.
/// </summary>
public class NowPageTests
{
    /// <summary>A context the framework's pages draw in: the docs' address their links read.</summary>
    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(DocsAddress.GitHub("bosbevk/louis-agent", "main"));
        return ctx;
    }

    /// <summary>The page opens with its heading, and says when the report was read in its own words.</summary>
    [Test]
    public void ThePage_DrawsTheReport_InItsWords()
    {
        using var ctx = Context();
        ctx.Services.AddSingleton(SampleNow.Browser(SampleNow.Serving()));

        var cut = ctx.Render<NowPage>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".now-board"), Has.Count.EqualTo(1)));
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent.Trim(), Is.EqualTo(NowPageWords.Words[NowPagePart.Title]));
            Assert.That(cut.Markup,
                Does.Contain(LiveNowWords.SayReadAt(NowPageWords.Reading, SampleNow.ReadAt, TimeZoneInfo.Local)));
        });
    }

    /// <summary>
    /// With the report drawn, every section is still a named area, and each part of the board is a place with its own
    /// address under the page's, so a link or the guide opens the page on what shipped.
    /// </summary>
    [Test]
    public void WithTheReport_EachPartOfTheBoard_HasItsOwnAddress()
    {
        using var ctx = Context();
        ctx.Services.AddSingleton(SampleNow.Browser(SampleNow.Serving()));
        var addresses = SiteAddresses.From("home", typeof(NowPage).Assembly);

        var cut = ctx.Render<NowPage>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".now-board"), Has.Count.EqualTo(1)));
        var ids = cut.FindAll("section").Select(section => section.GetAttribute("id") ?? "").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(ids, Is.EqualTo(new[] { "top", "busy", "shipped", "ahead" }));
            Assert.That(ids.Skip(1).Select(id => addresses.Address("/now", id)),
                Is.EqualTo(new[] { "/now/busy", "/now/shipped", "/now/ahead" }));
            Assert.That(addresses.Read("/now/ahead"), Is.EqualTo(new SiteAddress("/now", "ahead")));
        });
    }

    /// <summary>
    /// A refusal from the host says GitHub couldn't be reached, in the page's words, and links the work log and the
    /// TODO where the site's docs live.
    /// </summary>
    [Test]
    public void ARefusal_SaysGitHubCouldNotBeReached_AndLinksTheRecords()
    {
        using var ctx = Context();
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
    /// Drawn on the server, whose client has no address to ask, the page draws its heading and says, in its words,
    /// that it is reading, so a search engine reads the page and its share card its words.
    /// </summary>
    [Test]
    public void OnTheServer_ItDrawsItsHeading_AndSaysItIsReading()
    {
        using var ctx = Context();
        ctx.Services.AddSingleton(new HttpClient(SampleNow.Serving()));

        var cut = ctx.Render<NowPage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent.Trim(), Is.EqualTo(NowPageWords.Words[NowPagePart.Title]));
            Assert.That(cut.Markup, Does.Contain(NowPageWords.Reading[LiveNowPart.Waiting]));
        });
    }

    /// <summary>The page is in the menu, by its name, under Decide.</summary>
    [Test]
    public void ThePage_IsInTheMenu()
    {
        var decide = FrameworkContents.All.Groups.Single(group => group.Label == "Decide");

        Assert.That(decide.Entries, Does.Contain(new DocsEntry(NowPageWords.Words[NowPagePart.Name], "/now")));
    }
}
