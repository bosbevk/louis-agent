using LouisAgent.SiteNow.Reading.Busy;
using LouisAgent.SiteNow.Reading.Commits;
using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Tests.Reading.Busy;

/// <summary>
/// An open TODO row is busy when, in the last three weeks, one of its children landed in the work log or a commit's
/// scope named it or one of its children. It reads copies of the real TODO and work log, taken the same day, and a
/// few commits written here.
/// </summary>
public class BusyRuleTests
{
    /// <summary>The day the copies were taken, so the three weeks start on 10 November.</summary>
    private static readonly DateOnly Today = RepositoryCopies.Taken;

    /// <summary>The day of the commit for F169's seventh child, after its last child landed on 22 November.</summary>
    private static readonly DateOnly SeventhChildCommitted = new(2026, 11, 26);

    /// <summary>
    /// A few commits as GitHub would give them: one for a child of F169, a merge and a scope that is no item, which
    /// name nothing, and one for F92 that is older than the three weeks.
    /// </summary>
    private static readonly Commit[] Commits =
    [
        new("feat(f169.7): the sequence's last label on a phone", SeventhChildCommitted),
        new("Merge pull request #644 from bosbevk/feature/F172-what-we-are-building", new DateOnly(2026, 11, 29)),
        new("docs(roadmap): the dates table read again", new DateOnly(2026, 11, 28)),
        new("docs(f92): voice's draft plan", new DateOnly(2026, 11, 1)),
    ];

    /// <summary>
    /// F169 and F151 had children land in the three weeks, so they're busy, and F169's last day is its child's
    /// commit; F92's only commit is older, so it isn't. CL68 closed on 22 November, so it is no open row and never
    /// busy.
    /// </summary>
    [Test]
    public void OpenRowsWorkedOnLately_AreBusy()
    {
        var busy = Find().ToDictionary(item => item.Id);

        Assert.Multiple(() =>
        {
            Assert.That(busy, Does.ContainKey("F169").And.ContainKey("F151"));
            Assert.That(busy, Does.Not.ContainKey("F92").And.Not.ContainKey("CL68"));
            Assert.That(busy["F169"].LastWorkedOn, Is.EqualTo(SeventhChildCommitted));
            Assert.That(busy["F151"].LastWorkedOn, Is.EqualTo(new DateOnly(2026, 11, 16)));
        });
    }

    /// <summary>A commit for F169.7 counts for F169 only, never for F16, whose id F169 merely starts with.</summary>
    [Test]
    public void AChildsCommit_CountsOnTheDotBoundaryOnly()
    {
        var busy = Find().Select(item => item.Id).ToList();

        Assert.That(busy, Does.Contain("F169").And.Not.Contain("F16"));
    }

    /// <summary>The busiest lately comes first: F41's first child landed on the day the copies were taken.</summary>
    [Test]
    public void TheNewestWork_ComesFirst()
    {
        var busy = Find();

        Assert.Multiple(() =>
        {
            Assert.That(busy.Select(item => item.LastWorkedOn), Is.Ordered.Descending);
            Assert.That(busy[0].Id, Is.EqualTo("F41"));
            Assert.That(busy[0].LastWorkedOn, Is.EqualTo(Today));
        });
    }

    /// <summary>
    /// A row's parts are the children it names, and those in are the ones with a row in the whole work log; a row
    /// that names none has none planned and none in.
    /// </summary>
    [TestCase("F169", 7, 7)]
    [TestCase("F171", 1, 8)]
    [TestCase("F41", 1, 3)]
    [TestCase("F151", 0, 0)]
    public void ARowsParts_AreTheChildrenItNames(string id, int partsIn, int partsPlanned)
    {
        var item = Find().Single(item => item.Id == id);

        Assert.Multiple(() =>
        {
            Assert.That(item.PartsIn, Is.EqualTo(partsIn), "parts in");
            Assert.That(item.PartsPlanned, Is.EqualTo(partsPlanned), "parts planned");
        });
    }

    /// <summary>The busy items from the copies and the commits above, as the host would ask for them.</summary>
    private static IReadOnlyList<BusyItem> Find() =>
        BusyRule.Find(RepositoryCopies.Todo, RepositoryCopies.WorkLog, Commits, Today);
}
