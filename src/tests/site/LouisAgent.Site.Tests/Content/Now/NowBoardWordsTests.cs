using LouisAgent.Site.Content.Now;
using LouisAgent.Site.Tests.Pages.About;
using LouisAgent.Web.Controls.Now;
using LouisAgent.Web.Controls.Now.Parts;

namespace LouisAgent.Site.Tests.Content.Now;

/// <summary>
/// The words the site gives the framework's now board, for a business owner: its headings are the site's own, every
/// phrase it replaces is one the board says, none holds a colon or a semicolon or names a person, and the board still
/// shows each piece of work's id.
/// </summary>
public class NowBoardWordsTests
{
    /// <summary>The holes a phrase of the board is filled in at.</summary>
    private static readonly string[] Holes = ["{0}", "{1}", "{2}"];

    /// <summary>The parts whose words the site replaces, the rest left as the framework says them.</summary>
    private static IEnumerable<NowPart> Replaced() =>
        Enum.GetValues<NowPart>().Where(part => NowBoardWords.Words[part] != NowWords.Words[part]);

    /// <summary>The framework's board drawn from the sample, in the site's words.</summary>
    private static string BoardText(BunitContext ctx) =>
        ctx.Render<NowBoard>(parameters => parameters
                .Add(board => board.Report, SampleNow.Report)
                .Add(board => board.Words, NowBoardWords.Words))
            .Find(".now-board").TextContent;

    /// <summary>The three headings are the site's, in words a business owner uses.</summary>
    [Test]
    public void TheHeadings_AreTheSitesOwn() =>
        Assert.That(new[] { NowPart.BusyTitle, NowPart.ShippedTitle, NowPart.AheadTitle }.Select(part =>
                NowBoardWords.Words[part]),
            Is.EqualTo(new[] { "What we're working on", "Just finished", "What comes next" }));

    /// <summary>
    /// Every phrase the site replaces is one the board says: each piece of it between the holes reaches the board
    /// drawn from the sample.
    /// </summary>
    [Test]
    public void EveryReplacedPart_IsOneTheBoardSays()
    {
        using var ctx = new BunitContext();

        string text = BoardText(ctx);

        var unsaid = Replaced().Where(part => NowBoardWords.Words[part]
            .Split(Holes, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(piece => !text.Contains(piece)));
        Assert.Multiple(() =>
        {
            Assert.That(Replaced(), Is.Not.Empty);
            Assert.That(unsaid, Is.Empty);
        });
    }

    [Test]
    public void TheSiteWords_KeepThePartialReportNotice()
    {
        using var ctx = new BunitContext();
        var report = SampleNow.Report with { GitHubActivityAvailable = false };

        var text = ctx.Render<NowBoard>(parameters => parameters
                .Add(board => board.Report, report)
                .Add(board => board.Words, NowBoardWords.Words))
            .Find("[role='status']").TextContent;

        Assert.That(text, Does.Contain("only shows published work"));
    }

    /// <summary>The board in the site's words still shows each busy piece's id beside it.</summary>
    [Test]
    public void TheBoard_StillShowsTheIds()
    {
        using var ctx = new BunitContext();

        Assert.That(BoardText(ctx), Does.Contain("F169").And.Contain("F171"));
    }

    /// <summary>No words hold a colon or a semicolon: two clauses are two sentences.</summary>
    [Test]
    public void NoWords_HoldAColonOrASemicolon() =>
        Assert.That(NowBoardWords.Words.InOrder.Where(text => text.Contains(':') || text.Contains(';')), Is.Empty);

    /// <summary>The business speaks, so no words name the person who runs the site.</summary>
    [Test]
    public void NoWords_NameAPerson() =>
        Assert.That(NowBoardWords.Words.InOrder.Where(text => text.Contains("Louis")), Is.Empty);
}
