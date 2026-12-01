using LouisAgent.SiteNow.Reading.Roadmap;
using LouisAgent.Web.Now;

namespace LouisAgent.SiteNow.Tests.Reading.Roadmap;

/// <summary>
/// The roadmap's dates table turns into its milestones: each one's number, its name and when it is expected, in the
/// roadmap's own words. It reads a copy of the real roadmap.
/// </summary>
public class RoadmapReaderTests
{
    /// <summary>
    /// The four rows of the dates table are read, in the table's order, and nothing else: not its header, not its
    /// separator, and no other table of the roadmap.
    /// </summary>
    [Test]
    public void TheDatesTable_IsRead_AndNothingElse()
    {
        var milestones = RoadmapReader.Read(RepositoryCopies.Roadmap);

        Assert.That(milestones.Select(milestone => milestone.Number), Is.EqualTo(new[] { 1, 2, 3, 4 }));
    }

    /// <summary>
    /// A milestone reads as its name, without its number, and when it is expected, as the table says it.
    /// </summary>
    [Test]
    public void TheFirstMilestone_ReadsAsItsNameAndWhenItIsExpected()
    {
        var milestones = RoadmapReader.Read(RepositoryCopies.Roadmap);

        Assert.That(milestones[0], Is.EqualTo(new Milestone(1, "The engine and the API", "Around 2026-12-21")));
    }

    /// <summary>The last milestone is read whole too, with words that are no date at all.</summary>
    [Test]
    public void TheLastMilestone_ReadsAsItsNameAndWhenItIsExpected()
    {
        var milestones = RoadmapReader.Read(RepositoryCopies.Roadmap);

        Assert.That(milestones[^1], Is.EqualTo(new Milestone(4, "The hosted platform", "From March 2027")));
    }

    /// <summary>A roadmap without the dates table has no milestones, rather than an error.</summary>
    [Test]
    public void ARoadmapWithoutTheDatesTable_HasNoMilestones()
    {
        var milestones = RoadmapReader.Read("# Roadmap\n\n| 1. A table | elsewhere | 2 | Around 2026-12-21 |\n");

        Assert.That(milestones, Is.Empty);
    }

    /// <summary>
    /// The current milestone is the dates table's first, and its work is every id its work left names, in the order
    /// it names them, a child's id as it is written.
    /// </summary>
    [Test]
    public void TheCurrentWork_IsTheIdsTheFirstMilestonesWorkLeftNames() =>
        Assert.That(RoadmapReader.CurrentWork(RepositoryCopies.Roadmap).Select(id => id.Text),
            Is.EqualTo(new[]
            {
                "F41.2", "F41.3", "FX305", "F42", "F39", "F106.3.3", "F106.3.5", "F106.2", "F106.4", "F74"
            }));

    /// <summary>
    /// The current milestone is the dates table's first, the one the busy work belongs to, and the ones ahead are the
    /// rest, in the table's order.
    /// </summary>
    [Test]
    public void TheCurrentMilestone_IsTheFirst_AndTheRestAreAhead()
    {
        Assert.Multiple(() =>
        {
            Assert.That(RoadmapReader.Current(RepositoryCopies.Roadmap),
                Is.EqualTo(new Milestone(1, "The engine and the API", "Around 2026-12-21")));
            Assert.That(RoadmapReader.Ahead(RepositoryCopies.Roadmap).Select(milestone => milestone.Number),
                Is.EqualTo(new[] { 2, 3, 4 }));
        });
    }

    /// <summary>
    /// A roadmap without the dates table has no current milestone and none ahead, rather than an error.
    /// </summary>
    [Test]
    public void ARoadmapWithoutTheDatesTable_HasNoCurrentMilestone()
    {
        const string noDatesTable = "# Roadmap\n\n| 1. A table | F41 | 2 | Around 2026-12-21 |\n";

        Assert.Multiple(() =>
        {
            Assert.That(RoadmapReader.Current(noDatesTable), Is.Null);
            Assert.That(RoadmapReader.Ahead(noDatesTable), Is.Empty);
        });
    }

    /// <summary>A roadmap without the dates table names no current work, rather than an error.</summary>
    [Test]
    public void ARoadmapWithoutTheDatesTable_HasNoCurrentWork() =>
        Assert.That(RoadmapReader.CurrentWork("# Roadmap\n\n| 1. A table | F41 | 2 | Around 2026-12-21 |\n"),
            Is.Empty);
}
