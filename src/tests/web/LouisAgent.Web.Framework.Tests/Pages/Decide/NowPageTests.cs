using LouisAgent.Web.Docs;
using LouisAgent.Web.Docs.Contents;
using LouisAgent.Web.Framework.Content.Now;
using LouisAgent.Web.Framework.Content.Now.Parts;
using LouisAgent.Web.Controls.Site.Addresses;
using LouisAgent.Web.Framework.Pages.Decide;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Framework.Tests.Pages.Decide;

/// <summary>
/// What we are building, at <c>/now</c>: the page asks its own host for the report and draws it on the now board with
/// when it was read; when the host can't answer, it says GitHub couldn't be reached and draws no board, so a report
/// is never made up.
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

    /// <summary>
    /// The page opens with its heading, asks its host for the report, and draws it: the busy tiles, the shipped days,
    /// and the line that says when it was read.
    /// </summary>
    [Test]
    public void ThePage_DrawsTheReport_ItsHostServes()
    {
        using var ctx = Context();
        var host = SampleNow.Serving();
        ctx.Services.AddSingleton(SampleNow.Browser(host));

        var cut = ctx.Render<NowPage>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".now-board"), Has.Count.EqualTo(1)));
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent.Trim(), Is.EqualTo(NowPageWords.Words[NowPagePart.Title]));
            Assert.That(cut.FindAll(".now-busy article"), Has.Count.EqualTo(4));
            Assert.That(cut.FindAll(".now-shipped .timeline-entry"), Has.Count.EqualTo(2));
            Assert.That(cut.Markup, Does.Contain(NowPageWords.SayReadAt(SampleNow.ReadAt, TimeZoneInfo.Local)));
            Assert.That(host.Requests.Select(request => request.Url),
                Is.EqualTo(new[] { "http://localhost/v1/site/now" }));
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
    /// A refusal from the host says GitHub couldn't be reached, links the records there, and draws no board.
    /// </summary>
    [Test]
    public void ARefusal_SaysGitHubCouldNotBeReached_AndDrawsNoBoard()
    {
        using var ctx = Context();
        ctx.Services.AddSingleton(SampleNow.Browser(SampleNow.Refusing()));

        var cut = ctx.Render<NowPage>();

        cut.WaitForAssertion(() =>
            Assert.That(cut.Markup, Does.Contain(NowPageWords.Words[NowPagePart.Unreachable])));
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".now-board"), Is.Empty);
            Assert.That(cut.FindAll("a.doc-link").Select(link => link.GetAttribute("href")),
                Has.Some.EndsWith("src/docs/work-log.md"));
        });
    }

    /// <summary>
    /// Drawn on the server, whose client has no address to ask, the page asks nothing and draws its heading with no
    /// board and no failure, so a search engine reads the page and its share card its words.
    /// </summary>
    [Test]
    public void OnTheServer_ItAsksNothing_AndSaysNoFailure()
    {
        using var ctx = Context();
        var host = SampleNow.Serving();
        ctx.Services.AddSingleton(new HttpClient(host));

        var cut = ctx.Render<NowPage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent.Trim(), Is.EqualTo(NowPageWords.Words[NowPagePart.Title]));
            Assert.That(cut.FindAll(".now-board"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain(NowPageWords.Words[NowPagePart.Unreachable]));
            Assert.That(host.Requests, Is.Empty);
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
