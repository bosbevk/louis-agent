using LouisAgent.SiteNow.Reading.WorkLog;
using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Tests.Reading.WorkLog;

/// <summary>
/// The work log turns into what landed day by day: the features and cleanups by their headlines, the fixes counted,
/// the last three weeks only. It reads a copy of the real work log, so the numbers are the repository's own.
/// </summary>
public class WorkLogReaderTests
{
    /// <summary>The day the copy was taken, so the window falls where it fell that day.</summary>
    private static readonly DateOnly Today = RepositoryCopies.Taken;

    /// <summary>
    /// A busy day in the copy: eight features and six cleanups landed, CL68's own closing row among them, and seven
    /// fixes.
    /// </summary>
    private static readonly DateOnly TwentySecondOfNovember = new(2026, 11, 22);

    /// <summary>
    /// A day's features and cleanups are its items, and its fixes are only counted. CL68's own row goes, since its
    /// three children landed the same day.
    /// </summary>
    [Test]
    public void TheTwentySecondOfNovember_HasItsItems_AndCountsItsFixes()
    {
        var shipped = WorkLogReader.Read(RepositoryCopies.WorkLog, Today);

        var day = shipped.FirstOrDefault(day => day.Day == TwentySecondOfNovember);
        Assert.That(day, Is.Not.Null, "the day is read");
        Assert.Multiple(() =>
        {
            Assert.That(day!.Items, Has.Count.EqualTo(13));
            Assert.That(day.Fixes, Is.EqualTo(7));
            Assert.That(day.Items.Select(item => item.Id), Does.Not.Contain("FX220"));
        });
    }

    /// <summary>
    /// A headline is a row's words before its colon or the bracket of an aside, without the note that says whose
    /// child it is or that it closed, and a comma that is part of the headline stays.
    /// </summary>
    [TestCase("F169.4", "Flat has no depth")]
    [TestCase("F164.1", "The framework's pages")]
    [TestCase("F185.5", "The card, the brand and the close")]
    [TestCase("CL69", "The old words left in code")]
    [TestCase("F134.11", "The class chart, redone in the cards' look")]
    [TestCase("CL65.4", "What the old looks left")]
    [TestCase("CL65.5", "The pictures a project needs")]
    public void AnItem_ReadsAsItsHeadline(string id, string headline)
    {
        var shipped = WorkLogReader.Read(RepositoryCopies.WorkLog, Today);

        var headlines = shipped.SelectMany(day => day.Items).ToDictionary(item => item.Id, item => item.Headline);
        Assert.That(headlines, Does.ContainKey(id).WithValue(headline));
    }

    /// <summary>No headline runs past what a tile's title can hold, a row with no colon in it neither.</summary>
    [Test]
    public void NoHeadline_RunsPastSixtyCharacters()
    {
        var shipped = WorkLogReader.Read(RepositoryCopies.WorkLog, Today);

        var headlines = shipped.SelectMany(day => day.Items).Select(item => item.Headline).ToList();
        Assert.That(headlines, Is.Not.Empty);
        Assert.That(headlines, Has.All.Length.InRange(1, 60));
    }

    /// <summary>
    /// A closed parent's own row says again what its children's rows show, so it goes when a child landed in the
    /// same three weeks, and the children stay.
    /// </summary>
    [Test]
    public void AParentsOwnRow_Goes_WhenAChildIsInTheWindow()
    {
        var shipped = WorkLogReader.Read(RepositoryCopies.WorkLog, Today);

        var ids = shipped.SelectMany(day => day.Items).Select(item => item.Id).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(ids, Does.Not.Contain("CL68").And.Not.Contain("F127").And.Not.Contain("F140"));
            Assert.That(ids, Does.Not.Contain("F126").And.Not.Contain("F126.5"));
            Assert.That(ids, Does.Contain("CL68.1").And.Contain("F127.1").And.Contain("F140.1"));
            Assert.That(ids, Does.Contain("F126.5.1"));
        });
    }

    /// <summary>
    /// A parent whose children all landed before the three weeks keeps its row, and its headline drops the note
    /// about its children: "the parent", "all three children done" and "closed".
    /// </summary>
    [Test]
    public void AParentWithNoChildInTheWindow_Stays_WithoutItsNote()
    {
        const string workLog = """
            | Id | Done | What |
            |---|---|---|
            | CL68 | 2026-11-22 | Agents and their subagents, all three children done: no prompts/ wrapper |
            | F127 | 2026-11-13 | A site's areas in the framework, the parent: its eight children built |
            | F140 | 2026-11-30 | A host names its parts with one builder, closed: its three children built |
            | F140.1 | 2026-11-01 | The builder, and every console host on it: `AddLouisAgent` |
            """;

        var shipped = WorkLogReader.Read(workLog, Today);

        var headlines = shipped.SelectMany(day => day.Items).ToDictionary(item => item.Id, item => item.Headline);
        Assert.That(headlines, Is.EquivalentTo(new Dictionary<string, string>
        {
            ["CL68"] = "Agents and their subagents",
            ["F127"] = "A site's areas in the framework",
            ["F140"] = "A host names its parts with one builder",
        }));
    }

    /// <summary>Only the last 21 days are read, today among them, and the newest day comes first.</summary>
    [Test]
    public void OnlyTheLastThreeWeeks_AreRead_NewestFirst()
    {
        var shipped = WorkLogReader.Read(RepositoryCopies.WorkLog, Today);

        var days = shipped.Select(day => day.Day).ToList();
        Assert.That(days, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(days, Is.Ordered.Descending);
            Assert.That(days[0], Is.EqualTo(Today));
            Assert.That(days[^1], Is.EqualTo(new DateOnly(2026, 11, 10)));
        });
    }
}
