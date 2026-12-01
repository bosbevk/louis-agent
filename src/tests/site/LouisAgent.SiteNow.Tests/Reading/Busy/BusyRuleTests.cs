using LouisAgent.SiteNow.Reading.Busy;
using LouisAgent.SiteNow.Reading.Commits;
using LouisAgent.Web.Now;
using LouisAgent.Web.Now.Phases;

namespace LouisAgent.SiteNow.Tests.Reading.Busy;

/// <summary>
/// What we are busy with is the roadmap's current milestone: the items its first row's work left names, each folded
/// to its open row in the work log, once, in the roadmap's order. An id with no open row is left out. Each carries the
/// last day it was worked on in the three weeks, its parts when its row says how many children it has, and its
/// phase. It reads copies of the real work log and roadmap, taken the same day, and small ones written here.
/// </summary>
public class BusyRuleTests
{
    /// <summary>The day the copies were taken, so the three weeks start on 10 November.</summary>
    private static readonly DateOnly Today = RepositoryCopies.Taken;

    /// <summary>The day of a commit for a child of <c>F106</c>'s third child, inside the three weeks.</summary>
    private static readonly DateOnly F106ChildCommitted = new(2026, 11, 26);

    /// <summary>
    /// A few commits as GitHub would give them: one for a grandchild of <c>F106</c>, a merge and a scope that is no
    /// item, which name nothing, and one for <c>F42</c> that is older than the three weeks.
    /// </summary>
    private static readonly Commit[] Commits =
    [
        new("feat(f106.3.3): a step of the example", F106ChildCommitted),
        new("Merge pull request #644 from bosbevk/feature/F172-what-we-are-building", new DateOnly(2026, 11, 29)),
        new("docs(roadmap): the dates table read again", new DateOnly(2026, 11, 28)),
        new("docs(f42): safety's draft plan", new DateOnly(2026, 11, 1)),
    ];

    /// <summary>
    /// The busy work is milestone 1's work left, each id folded to its open row and each row once, in the roadmap's
    /// order: <c>F41.2</c> and <c>F41.3</c> are <c>F41</c>, and <c>F106</c>'s four parts are <c>F106</c>.
    /// </summary>
    [Test]
    public void TheBusyWork_IsTheCurrentMilestonesWork_InTheRoadmapsOrder() =>
        Assert.That(Find().Select(item => item.Id),
            Is.EqualTo(new[] { "F41", "FX305", "F42", "F39", "F106", "F74" }));

    /// <summary>
    /// A child's id folds to its own row only, never to a row whose id it merely starts with: <c>F169.7</c> is
    /// <c>F169</c>'s, not <c>F16</c>'s. An id with no open row, here <c>CL68</c>, is left out.
    /// </summary>
    [Test]
    public void AnId_FoldsToItsOwnRow_AndOneWithNoOpenRowIsLeftOut()
    {
        string workLog = Open("| F16 | Sixteen | Later |", "| F169 | The site | Now |");
        string roadmap = Roadmap("F169.7 (1), CL68 (1), F16 (1), F169.2 (1)");

        var busy = BusyRule.Find(workLog, roadmap, [], Today);

        Assert.That(busy.Select(item => item.Id), Is.EqualTo(new[] { "F169", "F16" }));
    }

    /// <summary>
    /// A piece carries the last day it was worked on in the three weeks, from the work log or a commit's scope, its
    /// children's included: <c>F41</c>'s first child landed the day the copies were taken, and <c>F106</c> had a
    /// grandchild's commit. A piece with no work in the three weeks has no day: <c>FX305</c> had none, and
    /// <c>F42</c>'s only commit is older.
    /// </summary>
    [Test]
    public void APiece_CarriesItsLastDayOfWork_OnlyWhenItHadSome()
    {
        var busy = Find().ToDictionary(item => item.Id);

        Assert.Multiple(() =>
        {
            Assert.That(busy["F41"].LastWorkedOn, Is.EqualTo(Today));
            Assert.That(busy["F106"].LastWorkedOn, Is.EqualTo(F106ChildCommitted));
            Assert.That(busy["FX305"].LastWorkedOn, Is.Null);
            Assert.That(busy["F42"].LastWorkedOn, Is.Null);
        });
    }

    /// <summary>
    /// A piece's parts are as many children as its row says it has, and those in are its own children with a row in
    /// the whole work log, named in the row or not. A row that doesn't say how many has none planned and none in,
    /// even when it names some, since its list may not be whole.
    /// </summary>
    [Test]
    public void APiecesParts_AreTheChildrenItsRowCounts()
    {
        string done = "| F900.1 | 2026-11-20 | The first |\n| F900.2 | 2026-11-21 | The second |\n";
        string counted = Open("| F900 | A thing in three children, F900.1 first | Now |") + done;
        string named = Open("| F900 | A thing: F900.1 and F900.2 | Now |") + done;

        var three = BusyRule.Find(counted, Roadmap("F900.3 (1)"), [], Today).Single();
        var none = BusyRule.Find(named, Roadmap("F900.3 (1)"), [], Today).Single();

        Assert.Multiple(() =>
        {
            Assert.That((three.PartsIn, three.PartsPlanned), Is.EqualTo((2, 3)));
            Assert.That((none.PartsIn, none.PartsPlanned), Is.EqualTo((0, 0)));
        });
    }

    /// <summary>A piece carries its row's phase, so a tile with no parts can say where it stands.</summary>
    [TestCase("F41", WorkPhase.Now)]
    [TestCase("FX305", WorkPhase.Now)]
    [TestCase("F74", WorkPhase.Now)]
    public void APiece_CarriesItsRowsPhase(string id, WorkPhase phase) =>
        Assert.That(Find().Single(item => item.Id == id).Phase, Is.EqualTo(phase));

    /// <summary>A roadmap without its dates table names no current milestone, so nothing is busy.</summary>
    [Test]
    public void WithNoDatesTable_NothingIsBusy() =>
        Assert.That(BusyRule.Find(RepositoryCopies.WorkLog, "# A roadmap", Commits, Today),
            Is.Empty);

    /// <summary>The busy items from the copies and the commits above, as the host would ask for them.</summary>
    private static IReadOnlyList<BusyItem> Find() =>
        BusyRule.Find(RepositoryCopies.WorkLog, RepositoryCopies.Roadmap, Commits, Today);

    /// <summary>A work log whose open table holds these rows, and a section after it.</summary>
    private static string Open(params string[] rows) =>
        $"## Open ({rows.Length})\n\n| Id | What | Phase |\n|---|---|---|\n{string.Join("\n", rows)}\n\n## Done\n\n";

    /// <summary>A roadmap whose dates table's first milestone has this work left, and a second one after it.</summary>
    private static string Roadmap(string workLeft) =>
        $"""
         ### When, at the pace so far

         | Milestone | Work left | Days of work | Expected |
         |---|---|---|---|
         | 1. The first | {workLeft} | About 2 | Soon |
         | 2. The second | F999 (1) | 1 | Later |
         """;
}
