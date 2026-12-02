using LouisAgent.Abstractions.Words;
using LouisAgent.Choices;
using LouisAgent.Web.Controls.Loading;
using LouisAgent.Web.Controls.Now;
using LouisAgent.Web.Controls.Now.Parts;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Tests.Controls.Now;

/// <summary>
/// The body of a /now page: it asks its site's host for the report and, while it waits, shows the board's outline,
/// its waiting words for a screen reader; then it draws when
/// the report was read and the board, its parts each at their own address; when the host refuses or answers with
/// something that isn't a report, it says so in the page's words and shows the page's links to the records, with no
/// board, so a report is never made up.
/// </summary>
public class LiveNowBoardTests
{
    /// <summary>A page's words for what it says around the board.</summary>
    private static readonly PartWords<LiveNowPart, string> Words = PartWords<LiveNowPart, string>.Of(part =>
        part switch
        {
            LiveNowPart.Waiting => "Reading the report.",
            LiveNowPart.ReadAt => "Read on {0} at {1}.",
            LiveNowPart.Unreachable => "The report couldn't be read.",
            _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
        });

    /// <summary>The page's links to its records, which the board shows when there is no report.</summary>
    private const string Records = """<a class="doc-link" href="/the-log">The log</a>""";

    /// <summary>The live board in a page's words, asking through the given client, if any.</summary>
    private static IRenderedComponent<LiveNowBoard> Live(BunitContext ctx, HttpClient? client,
        PartWords<NowPart, string>? boardWords = null)
    {
        if (client is not null) ctx.Services.AddSingleton(client);
        return ctx.Render<LiveNowBoard>(parameters => parameters
            .Add(live => live.Words, Words)
            .Add(live => live.BoardWords, boardWords)
            .Add(live => live.Records, Records));
    }

    /// <summary>
    /// It asks its host once and draws the report: when it was read, in the visitor's time, then the board, its parts
    /// each at their own address.
    /// </summary>
    [Test]
    public void ItDrawsTheReport_ItsHostServes()
    {
        using var ctx = new BunitContext();
        var host = SampleNow.Serving();

        var cut = Live(ctx, SampleNow.Browser(host));

        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".now-board"), Has.Count.EqualTo(1)));
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".band-note").TextContent,
                Is.EqualTo(LiveNowWords.SayReadAt(Words, SampleNow.ReadAt, TimeZoneInfo.Local)));
            Assert.That(cut.FindAll(".now-busy article"), Has.Count.EqualTo(2));
            Assert.That(cut.FindAll("section[id]").Select(part => part.Id),
                Is.EqualTo(new[] { "busy", "shipped", "ahead" }));
            Assert.That(cut.FindAll("a.doc-link"), Is.Empty);
            Assert.That(cut.FindAll(".loader"), Is.Empty);
            Assert.That(host.Requests.Select(request => request.Url),
                Is.EqualTo(new[] { "http://localhost/v1/site/now" }));
        });
    }

    /// <summary>The board's words a page gives reach the board.</summary>
    [Test]
    public void ThePagesBoardWords_ReachTheBoard()
    {
        using var ctx = new BunitContext();
        var boardWords = PartWords<NowPart, string>.Of(part =>
            part == NowPart.BusyTitle ? "On the bench" : NowWords.Words[part]);

        var cut = Live(ctx, SampleNow.Browser(SampleNow.Serving()), boardWords);

        cut.WaitForAssertion(() => Assert.That(cut.Find(".now-busy h2").TextContent, Is.EqualTo("On the bench")));
    }

    /// <summary>A refusal, or an answer that isn't a report, says so, shows the records and draws no board.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public void WithNoReport_ItSaysSo_AndShowsTheRecords(bool garbled)
    {
        using var ctx = new BunitContext();
        var host = garbled ? SampleNow.Garbled() : SampleNow.Refusing();

        var cut = Live(ctx, SampleNow.Browser(host));

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain(Words[LiveNowPart.Unreachable])));
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".now-board"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain(Words[LiveNowPart.Waiting]));
            Assert.That(cut.FindAll("a.doc-link").Select(link => link.GetAttribute("href")),
                Is.EqualTo(new[] { "/the-log" }));
        });
    }

    /// <summary>
    /// Drawn on the server, whose client has no address to ask, it asks nothing and shows the board's outline while it
    /// waits, its waiting words for a screen reader, with no board and no failure, so the browser's app fills it in.
    /// </summary>
    [Test]
    public void OnTheServer_ItAsksNothing_AndShowsTheBoardsOutline()
    {
        using var ctx = new BunitContext();
        var host = SampleNow.Serving();

        var cut = Live(ctx, new HttpClient(host));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".loader").GetAttribute("data-shape"), Is.EqualTo(LoaderShape.Board.Wire()));
            Assert.That(cut.Find(".loader .visually-hidden").TextContent, Is.EqualTo(Words[LiveNowPart.Waiting]));
            Assert.That(cut.FindAll(".band-note"), Is.Empty);
            Assert.That(cut.FindAll(".now-board"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain(Words[LiveNowPart.Unreachable]));
            Assert.That(cut.FindAll("a.doc-link"), Is.Empty);
            Assert.That(host.Requests, Is.Empty);
        });
    }

    /// <summary>
    /// When it was read is said in the visitor's zone, two hours ahead of UTC here, in the page's words.
    /// </summary>
    [Test]
    public void TheReadLine_SaysTheMoment_InTheVisitorsZone()
    {
        var twoHoursAhead = TimeZoneInfo.CreateCustomTimeZone("Two ahead", TimeSpan.FromHours(2), "Two ahead",
            "Two ahead");

        string line = LiveNowWords.SayReadAt(Words, new DateTimeOffset(2026, 11, 22, 12, 10, 0, TimeSpan.Zero),
            twoHoursAhead);

        Assert.That(line, Is.EqualTo("Read on 22 Nov 2026 at 14:10."));
    }
}
