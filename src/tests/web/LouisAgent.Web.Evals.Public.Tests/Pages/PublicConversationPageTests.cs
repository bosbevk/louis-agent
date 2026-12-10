using System.Net;
using System.Net.Http.Json;
using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Json;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Contracts.Transcripts;
using LouisAgent.Web.Controls.Bands;
using LouisAgent.Web.Controls.Site.Meta;
using LouisAgent.Web.Evals.Components.Conversations;
using LouisAgent.Web.Evals.Public.Pages;
using LouisAgent.Web.Evals.Public.Runs;
using LouisAgent.Web.Evals.Public.Words;
using LouisAgent.Web.Evals.Public.Words.Parts;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Evals.Public.Tests.Pages;

/// <summary>
/// A conversation of the published run, read turn by turn with every mark and the judge's reasons, one repeat at a
/// time, with nothing that changes a mark and a way back to the Evals page.
/// </summary>
public class PublicConversationPageTests
{
    private const string Pricing = "guide-pricing";

    /// <summary>The name the test site's pages' titles end with.</summary>
    private const string SiteName = "a-test-site";

    private static readonly DateTimeOffset Started = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly ResolvedModel OnHaiku = new("anthropic", "claude-haiku-5-5", "low");

    /// <summary>Each part of the page is a band with its own id, so each has an address a link can name.</summary>
    [Test]
    public void EachPart_IsABandWithItsOwnId()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Pricing, 1);

        var ids = page.FindAll("section.band").Select(band => band.Id).ToList();

        Assert.That(ids, Is.EqualTo(new[] { "top", "the-turns", "this-repeat" }));
    }

    /// <summary>The page's index names each band in words, never by its id, as a site's "on this page" list shows it.</summary>
    [Test]
    public void EachBand_IsNamedInWordsInThePagesIndex()
    {
        using var ctx = new BunitContext();
        var areas = new PageAreas();
        Render(ctx, Run(), Pricing, 1, areas);

        var unnamed = areas.Items.Where(entry => entry.Label == entry.Id).Select(entry => entry.Id);

        Assert.That(areas.Items, Has.Count.EqualTo(3));
        Assert.That(unnamed, Is.Empty);
    }

    /// <summary>A turn shows what was asked, what the agent answered, and each mark with the judge's reason.</summary>
    [Test]
    public void TheTurns_ShowTheAskTheAnswerTheMarksAndTheJudgesReasons()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Pricing, 2);

        string turns = page.Find("#the-turns").TextContent;

        Assert.That(turns, Does.Contain("Where can I see what it costs?").And.Contain("Pricing is on the pricing page.")
            .And.Contain("Names the page").And.Contain("It names the pricing page.")
            .And.Contain("Answers kindly").And.Contain("It sounds curt."));
    }

    /// <summary>The repeat switch links each repeat at its public address, never the admin's.</summary>
    [Test]
    public void TheRepeatSwitch_LinksEachRepeatsPublicPage()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Pricing, 1);

        var links = page.FindComponent<RepeatSwitch>().FindAll("a").Select(link => link.GetAttribute("href"));

        Assert.That(links, Is.EqualTo(new[] { "/evals/run/guide-pricing/1", "/evals/run/guide-pricing/2" }));
    }

    /// <summary>With no repeat in the address, the first failed repeat opens, the one worth reading first.</summary>
    [Test]
    public void NoRepeatInTheAddress_OpensTheFirstFailed()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Pricing, null);

        Assert.That(page.Find("#top").TextContent, Does.Contain("This is repeat 2."));
        Assert.That(page.Find("#the-turns").TextContent, Does.Contain("It sounds curt."));
    }

    /// <summary>
    /// Nothing on the page flips, undoes or copies, a flipped mark's note stays unshown, and no turn speaks to the
    /// visitor as the one who flipped it.
    /// </summary>
    [Test]
    public void NothingFlipsUndoesOrCopies_AndNoTurnSaysYour()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Pricing, 1);

        var presses = page.FindAll("button, a").Select(press => press.TextContent).ToList();

        Assert.That(presses, Has.None.Contain("flip").IgnoreCase.And.None.Contain("undo").IgnoreCase
            .And.None.Contain("copy").IgnoreCase);
        Assert.That(page.Markup, Does.Not.Contain("undo").IgnoreCase.And.Not.Contain("copy").IgnoreCase
            .And.Not.Contain("Read it again."));
        Assert.That(page.Find("#the-turns").TextContent, Does.Contain("A person flipped this")
            .And.Not.Contain("your").IgnoreCase.And.Not.Contain("you ").IgnoreCase);
    }

    /// <summary>The page's head says how the conversation went to a visitor, never as the one who flipped it.</summary>
    [Test]
    public void TheHead_SaysAPersonFlipped_NeverYou()
    {
        using var ctx = new BunitContext();
        var flipped = Run() with { Conversations = [new ConversationRun(Pricing, 1, [FlippedRepeat(1)])] };
        var page = Render(ctx, flipped, Pricing, null);

        string top = page.Find("#top").TextContent;

        Assert.That(top, Does.Contain("Passed after a person's flip").And.Not.Contain("your").IgnoreCase);
        Assert.That(page.Find("#this-repeat").TextContent, Does.Not.Contain("your").IgnoreCase);
    }

    /// <summary>
    /// The page's own words hold no colon, a flipped repeat's and a failed one's: the test's asks, answers, marks and
    /// the judge's reasons hold none, so a colon on the page could only be ours.
    /// </summary>
    [TestCase(1)]
    [TestCase(2)]
    public void ThePagesOwnWords_HoldNoColon(int repeat)
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Pricing, repeat);

        string words = string.Join(" ", page.FindAll("section.band").Select(band => band.TextContent));

        Assert.That(words, Does.Not.Contain(": "));
    }

    /// <summary>The page leads back to the Evals page.</summary>
    [Test]
    public void ThePage_LeadsBackToTheEvalsPage()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Pricing, 1);

        Assert.That(page.Find("[data-part=conversation-back]").GetAttribute("href"), Is.EqualTo("/evals"));
    }

    /// <summary>A conversation the run doesn't hold says so plainly, with the way back, and draws no turns.</summary>
    [Test]
    public void AConversationTheRunDoesntHold_SaysSo_WithTheWayBack()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), "guide-nope", null);

        Assert.That(page.Find("#top").TextContent, Does.Contain("This run has no conversation guide-nope."));
        Assert.That(page.Find("[data-part=conversation-back]").GetAttribute("href"), Is.EqualTo("/evals"));
        Assert.That(page.FindAll("#the-turns"), Is.Empty);
    }

    /// <summary>A repeat the conversation doesn't hold says so plainly, and draws no turns.</summary>
    [Test]
    public void ARepeatTheConversationDoesntHold_SaysSo()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Pricing, 7);

        Assert.That(page.Find("#top").TextContent, Does.Contain("This conversation has no repeat 7."));
        Assert.That(page.FindAll("#the-turns"), Is.Empty);
    }

    /// <summary>
    /// A site that publishes no run says there is no conversation to show, with the way back, and draws no turns.
    /// </summary>
    [Test]
    public void NoPublishedRun_SaysThereIsNoConversationToShow()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, null, Pricing, null);

        Assert.That(page.Find("#top").TextContent,
            Does.Contain("No run is published here yet, so there is no conversation to show."));
        Assert.That(page.Find("[data-part=conversation-back]").GetAttribute("href"), Is.EqualTo("/evals"));
        Assert.That(page.FindAll("#the-turns"), Is.Empty);
    }

    /// <summary>
    /// The page says what it is to a search engine, under a title that names the conversation and ends with the site's
    /// name.
    /// </summary>
    [Test]
    public void ThePage_HasATitleAndADescriptionForSearch()
    {
        using var ctx = new BunitContext();
        var page = Render(ctx, Run(), Pricing, 1);

        var title = ctx.Render(page.FindComponent<PageTitle>().Instance.ChildContent!);

        Assert.That(title.Markup, Is.EqualTo($"guide-pricing, a conversation the agent was tested on · {SiteName}"));
        Assert.That(page.FindComponent<PageHead>().Instance.Description,
            Is.EqualTo(PublicEvalsWords.Words[PublicEvalsPart.ConversationPageDescription]));
        Assert.That(page.Markup, Does.Not.Contain("/admin"));
    }

    /// <summary>
    /// The page for a conversation and a repeat, over a stub of the site that publishes this run, or none, inside a
    /// frame that lists the page's areas when one is given.
    /// </summary>
    private static IRenderedComponent<PublicConversationPage> Render(BunitContext ctx, EvalRun? run,
        string conversation, int? repeat, PageAreas? areas = null)
    {
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var http = new HttpClient(new StubHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/evals/guide.json" when run is not null => Json(run),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        }))
        { BaseAddress = new Uri("http://localhost/") };
        ctx.Services.AddSingleton(new PublishedRun(new SiteFilesOverHttp(http), "guide"));
        ctx.Services.AddSingleton<PublicRunAddresses>();
        ctx.Services.AddSingleton(new PublicEvalsSite(SiteName, "A test page"));

        var page = ctx.Render<PublicConversationPage>(parameters =>
        {
            parameters.Add(p => p.Conversation, conversation).Add(p => p.Repeat, repeat);
            if (areas is not null) parameters.AddCascadingValue(areas);
        });
        page.WaitForState(() => page.FindAll("[data-part=public-run-loading]").Count == 0, TimeSpan.FromSeconds(10));
        return page;
    }

    /// <summary>An answer of this value, written as a run is written.</summary>
    private static HttpResponseMessage Json<T>(T value) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(value, options: RunJson.Options) };

    /// <summary>
    /// A finished run of one conversation asked twice: repeat 1 passed after a person flipped a mark, and repeat 2
    /// failed a criterion the judge explains.
    /// </summary>
    private static EvalRun Run() =>
        new("20261209-063633-guide", "guide", "louis-agent-guide", OnHaiku, OnHaiku, RunKind.Live, 2, Started,
            [new ConversationRun(Pricing, 2, [FlippedRepeat(1), FailedRepeat(2)])])
        {
            Status = RunStatus.Finished,
            EndedAt = Started.AddSeconds(48)
        };

    /// <summary>A repeat of one turn whose one criterion the judge missed and a person flipped to met, with a note.</summary>
    private static RepeatRun FlippedRepeat(int number)
    {
        var criterion = new Mark("Names the page", false, "It doesn't name a page.")
        {
            Flip = new Flip(Started, "Read it again.")
        };
        return new RepeatRun(number, [Turn([new Mark("no-error", true, "No error.")], [criterion])]);
    }

    /// <summary>A repeat of one turn that names the page but fails a criterion, with the judge's reasons.</summary>
    private static RepeatRun FailedRepeat(int number) =>
        new(number,
        [
            Turn([new Mark("no-error", true, "No error.")],
            [
                new Mark("Names the page", true, "It names the pricing page."),
                new Mark("Answers kindly", false, "It sounds curt.")
            ])
        ]);

    /// <summary>One turn asking where to see the cost, with these marks.</summary>
    private static TurnRun Turn(List<Mark> facts, List<Mark> criteria)
    {
        var transcript = new TurnTranscript("Where can I see what it costs?", "Pricing is on the pricing page.", [],
            TimeSpan.FromSeconds(4));
        return new TurnRun(transcript, facts, criteria, 0.001m, "USD");
    }
}
