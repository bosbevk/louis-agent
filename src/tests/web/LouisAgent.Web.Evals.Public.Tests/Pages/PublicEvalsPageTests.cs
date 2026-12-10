using System.Net;
using System.Net.Http.Json;
using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Json;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Contracts.Transcripts;
using LouisAgent.Web.Controls.Site.Meta;
using LouisAgent.Web.Evals.Public.Pages;
using LouisAgent.Web.Evals.Public.Runs;
using LouisAgent.Web.Evals.Public.Words;
using LouisAgent.Web.Evals.Public.Words.Parts;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Evals.Public.Tests.Pages;

/// <summary>
/// The public Evals page explains how an agent is tested, each part at its own address, then shows the run the site
/// publishes, read-only, under the line that says it is a snapshot: when, on which commit, on which models and why.
/// </summary>
public class PublicEvalsPageTests
{
    // Noon, so the day is the same in any browser's own time.
    /// <summary>The name the test site's pages' titles end with.</summary>
    private const string SiteName = "a-test-site";

    /// <summary>What the test site calls the Evals page.</summary>
    private const string PageName = "A test page";

    private static readonly DateTimeOffset Started = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly ResolvedModel OnHaiku = new("anthropic", "claude-haiku-5-5", "low");
    private static readonly ResolvedModel JudgeOnSonnet = new("anthropic", "claude-sonnet-5-5", "high");
    private static readonly PublishedRunNote Note = new("aa5e1bcc4", "Two misses the judge explains well.");

    /// <summary>Each part of the page is a band with its own id, so each has an address a link can name.</summary>
    [Test]
    public void EachPart_IsABandWithItsOwnAddress()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Note);

        var ids = page.FindAll("section.band").Select(band => band.Id).ToList();

        Assert.That(ids, Is.EqualTo(new[] { "top", "how-it-works", "the-run", "the-conversations" }));
    }

    /// <summary>The explainer says what an eval is made of, in its four tiles.</summary>
    [Test]
    public void TheExplainer_ShowsItsFourTiles()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Note);

        string top = page.Find("#top").TextContent;
        var tiles = page.FindAll("#how-it-works article h3").Select(tile => tile.TextContent).ToList();

        Assert.That(top, Does.Contain("How we test the agent you'd put on your site."));
        Assert.That(tiles,
            Is.EqualTo(new[]
            {
                "A visitor's words", "Facts, checked in code", "A judge, with its reason", "Several times over"
            }));
    }

    /// <summary>
    /// The run says it is a published snapshot: the day it ran, its commit, why it was picked, and the agent's model
    /// and the judge's.
    /// </summary>
    [Test]
    public void ThePublishedRun_SaysItIsASnapshot_WhenCommitWhyAndModels()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Note);

        string run = page.Find("#the-run").TextContent;

        Assert.That(run, Does.Contain("A published snapshot, not a live test.").And.Contain("9 December 2026")
            .And.Contain("Its figures count this one run, and another run can score differently.")
            .And.Contain("aa5e1bcc4").And.Contain("Two misses the judge explains well.")
            .And.Contain("claude-haiku-5-5").And.Contain("claude-sonnet-5-5"));
    }

    /// <summary>A run published with no note beside it still says when it ran, and names no commit.</summary>
    [Test]
    public void ARunWithNoNote_SaysWhenItRan_AndNoCommit()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), null);

        string run = page.Find("#the-run").TextContent;

        Assert.That(run, Does.Contain("A published snapshot, not a live test.").And.Contain("9 December 2026")
            .And.Contain("Its figures count this one run, and another run can score differently.")
            .And.Not.Contain("commit"));
    }

    /// <summary>The run's figures are its own answers: how many passed, of how many, and the marks met.</summary>
    [Test]
    public void TheRunsFigures_AreItsOwnAnswers()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Note);

        string figures = page.Find("#the-run .figures").TextContent;

        Assert.That(page.Find("[data-part=public-run-passed] .figure-value").TextContent.Trim(), Is.EqualTo("1"));
        Assert.That(figures, Does.Contain("of 2 passed").And.Contain("Facts met").And.Contain("2 of 2")
            .And.Contain("Criteria met").And.Contain("2 of 3"));
    }

    /// <summary>
    /// Each conversation is a row, failed first, that links to its public page, never the admin's; nothing on the page
    /// offers to flip or undo a mark.
    /// </summary>
    [Test]
    public void TheConversations_LinkToTheirPublicPages_AndNothingFlips()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Note);

        var links = page.FindAll("#the-conversations a").Select(link => link.GetAttribute("href")).ToList();

        Assert.That(links, Is.EqualTo(new[] { "/evals/run/guide-pricing", "/evals/run/guide-what-is" }));
        Assert.That(page.Markup, Does.Not.Contain("/admin").And.Not.Contain("flip").IgnoreCase
            .And.Not.Contain("undo").IgnoreCase);
    }

    /// <summary>
    /// The conversations' rows hold no colon, a failed row's miss too: the test's asks and marks hold none, so a colon
    /// there could only be ours.
    /// </summary>
    [Test]
    public void TheConversationsRows_HoldNoColon()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Note);

        string rows = page.Find("#the-conversations").TextContent;

        Assert.That(rows, Does.Contain("Names the page").And.Not.Contain(": "));
    }

    /// <summary>
    /// A conversation that passed only after a person flipped a mark says so to a visitor, and nothing among the
    /// conversations speaks to the visitor as the one who flipped it.
    /// </summary>
    [Test]
    public void AConversationPassedAfterAFlip_SaysAPersonFlippedIt_NeverYou()
    {
        using var ctx = new BunitContext();
        var flipped = Run() with { Conversations = [new ConversationRun("guide-pricing", 1, [FlippedRepeat()])] };
        var page = Render(ctx, flipped, Note);

        Assert.That(page.Find("[data-part=conversation-flipped]").TextContent,
            Is.EqualTo("Passed after a person's flip"));
        Assert.That(page.Find("#the-conversations").TextContent, Does.Not.Contain("your").IgnoreCase);
    }

    /// <summary>A site that publishes no run says so plainly, and shows no figures and no conversations.</summary>
    [Test]
    public void NoPublishedRun_SaysSoPlainly()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, null, null);

        string run = page.Find("#the-run").TextContent;

        Assert.That(run, Does.Contain(PublicEvalsWords.Words[PublicEvalsPart.NoRun]));
        Assert.That(page.FindAll(".figures"), Is.Empty);
        Assert.That(page.FindAll("#the-conversations"), Is.Empty);
    }

    /// <summary>A site whose run can't be read says so, rather than that it publishes none.</summary>
    [Test]
    public void ARunThatCantBeRead_SaysSo()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, _ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        string run = page.Find("#the-run").TextContent;

        Assert.That(run, Does.Contain(PublicEvalsWords.Words[PublicEvalsPart.CouldNotRead])
            .And.Not.Contain(PublicEvalsWords.Words[PublicEvalsPart.NoRun]));
    }

    /// <summary>
    /// The page says what it is to a search engine, under a title of the name the site gives it and the site's own.
    /// </summary>
    [Test]
    public void ThePage_HasATitleAndADescriptionForSearch()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Note);

        var title = ctx.Render(page.FindComponent<PageTitle>().Instance.ChildContent!);

        Assert.That(title.Markup, Is.EqualTo($"{PageName} · {SiteName}"));
        Assert.That(page.FindComponent<PageHead>().Instance.Description,
            Is.EqualTo(PublicEvalsWords.Words[PublicEvalsPart.PageDescription]));
    }

    /// <summary>The page over a stub of the site that publishes this run and this note, or none.</summary>
    private static IRenderedComponent<PublicEvalsPage> Render(BunitContext ctx, EvalRun? run, PublishedRunNote? note) =>
        Render(ctx, request => request.RequestUri!.AbsolutePath switch
        {
            "/evals/guide.json" when run is not null => Json(run),
            "/evals/guide.note.json" when note is not null => Json(note),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        });

    /// <summary>The page over a stub of the site that answers as given, once the run has been read.</summary>
    private static IRenderedComponent<PublicEvalsPage> Render(BunitContext ctx,
        Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var http = new HttpClient(new StubHandler(answer)) { BaseAddress = new Uri("http://localhost/") };
        ctx.Services.AddSingleton(new PublishedRun(new SiteFilesOverHttp(http), "guide"));
        ctx.Services.AddSingleton<PublicRunAddresses>();
        ctx.Services.AddSingleton(new PublicEvalsSite(SiteName, PageName));

        var page = ctx.Render<PublicEvalsPage>();
        page.WaitForState(() => page.FindAll("[data-part=public-run-loading]").Count == 0, TimeSpan.FromSeconds(10));
        return page;
    }

    /// <summary>An answer of this value, written as a run is written.</summary>
    private static HttpResponseMessage Json<T>(T value) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(value, options: RunJson.Options) };

    /// <summary>A finished run of two conversations. guide-what-is passed, and guide-pricing failed a criterion.</summary>
    private static EvalRun Run() =>
        new("20261209-063633-guide", "guide", "louis-agent-guide", OnHaiku, JudgeOnSonnet, RunKind.Live, 1, Started,
        [
            new ConversationRun("guide-what-is", 1, [Repeat("What is louis-agent?", met: true)]),
            new ConversationRun("guide-pricing", 1, [Repeat("Where can I see what it costs?", met: false)])
        ])
        {
            Status = RunStatus.Finished,
            EndedAt = Started.AddSeconds(48)
        };

    /// <summary>A repeat of one turn, its fact met and its criteria met or one of them not.</summary>
    private static RepeatRun Repeat(string ask, bool met)
    {
        var transcript = new TurnTranscript(ask, "An answer.", [], TimeSpan.FromSeconds(4));
        List<Mark> facts = [new("no-error", true, "No error.")];
        List<Mark> criteria = met
            ? [new("Answers the ask", true, "It does.")]
            : [new("Answers the ask", true, "It does."), new("Names the page", false, "It doesn't.")];
        return new RepeatRun(1, [new TurnRun(transcript, facts, criteria, 0.001m, "USD")]);
    }

    /// <summary>A repeat of one turn whose one criterion the judge missed and a person flipped to met.</summary>
    private static RepeatRun FlippedRepeat()
    {
        var transcript =
            new TurnTranscript("Where can I see what it costs?", "An answer.", [], TimeSpan.FromSeconds(4));
        var criterion = new Mark("Names the page", false, "It doesn't.") { Flip = new Flip(Started, "Read again.") };
        return new RepeatRun(1, [new TurnRun(transcript, [], [criterion], 0.001m, "USD")]);
    }
}
