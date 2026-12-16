using LouisAgent.Web.Controls.Now;
using LouisAgent.Web.Controls.Now.Parts;
using LouisAgent.Web.Now;
using LouisAgent.Web.Now.Phases;

namespace LouisAgent.Web.Tests.Controls.Now;

/// <summary>
/// Every part of the now board has its words, none with a colon or a semicolon, a busy tile's badge says its parts or
/// its phase, and a day's chips leave out a count of none (ADR 0132).
/// </summary>
public class NowWordsTests
{
    /// <summary>No part of the board is left without its words.</summary>
    [Test]
    public void EveryPart_HasItsWords() =>
        Assert.That(Enum.GetValues<NowPart>().Where(part => string.IsNullOrWhiteSpace(NowWords.Words[part])),
            Is.Empty);

    /// <summary>No words of the board hold a colon or a semicolon: two clauses are two sentences.</summary>
    [Test]
    public void NoWords_HoldAColonOrASemicolon() =>
        Assert.That(NowWords.Words.InOrder.Where(text => text.Contains(':') || text.Contains(';')), Is.Empty);

    /// <summary>
    /// A busy tile's badge says how many parts are in when its work names them, whatever its phase; its phase when it
    /// names none; and nothing when it has neither, rather than a plan the records never said.
    /// </summary>
    [Test]
    public void ABadge_SaysThePartsIn_ElseThePhase_ElseNothing()
    {
        var withParts = Busy(5, 8, WorkPhase.Later);
        var noParts = Busy(0, 0, WorkPhase.Later);
        var noPhase = Busy(0, 0, null);

        Assert.Multiple(() =>
        {
            Assert.That(NowWords.SayBadge(NowWords.Words, withParts), Is.EqualTo("5 of 8 parts in"));
            Assert.That(NowWords.SayBadge(NowWords.Words, noParts), Is.EqualTo("Later"));
            Assert.That(NowWords.SayBadge(NowWords.Words, noPhase), Is.Null);
        });
    }

    /// <summary>
    /// The busy heading names the milestone the work belongs to and when it is expected, in one sentence; with no
    /// milestone it says only that we're busy.
    /// </summary>
    [Test]
    public void TheBusyTitle_NamesTheCurrentMilestone_ElseSaysBusyWith()
    {
        var current = new Milestone(1, "The engine and the API", "Around 2026-12-21");

        Assert.Multiple(() =>
        {
            Assert.That(NowWords.SayBusyTitle(NowWords.Words, current),
                Is.EqualTo("Busy with The engine and the API, expected around 2026-12-21"));
            Assert.That(NowWords.SayBusyTitle(NowWords.Words, null), Is.EqualTo("Busy with"));
        });
    }

    /// <summary>Each phase has its own words on a badge, in the plan's order.</summary>
    [Test]
    public void EachPhase_HasItsOwnWords() =>
        Assert.That(Enum.GetValues<WorkPhase>().Select(phase => NowWords.SayBadge(NowWords.Words, Busy(0, 0, phase))),
            Is.EqualTo(new[] { "Now", "Next", "Later", "A cleanup", "A fix", "Waiting" }));

    /// <summary>A day of only fixes, or with no fixes at all, shows only the chip it has a count for.</summary>
    [Test]
    public void ADaysChips_LeaveOutACountOfNone()
    {
        var onlyFixes = new ShippedDay(new DateOnly(2026, 11, 19), [], 2);
        var noFixes = new ShippedDay(new DateOnly(2026, 11, 18), [new ShippedItem("F160", "A thing")], 0);

        Assert.Multiple(() =>
        {
            Assert.That(NowWords.SayChips(NowWords.Words, onlyFixes), Is.EqualTo(new[] { "2 fixes" }));
            Assert.That(NowWords.SayChips(NowWords.Words, noFixes), Is.EqualTo(new[] { "1 shipped" }));
        });
    }

    /// <summary>A milestone with no description says its name, then when it is expected, as it always did.</summary>
    [Test]
    public void AMilestoneWithNoDetail_SaysItsNameThenWhenItIsExpected()
    {
        var step = NowWords.SayMilestone(NowWords.Words, new Milestone(2, "The night watcher", "Around 2027-01-25"));

        Assert.Multiple(() =>
        {
            Assert.That(step.Title, Is.EqualTo("The night watcher."));
            Assert.That(step.Text, Is.EqualTo("Around 2027-01-25."));
        });
    }

    /// <summary>A milestone with a description says it as a sentence, then when it is expected.</summary>
    [Test]
    public void AMilestoneWithADetail_SaysItAsASentence_ThenWhenItIsExpected()
    {
        var milestone = new Milestone(2, "The night watcher", "Around 28 February 2027", "A night watcher for a gate");

        var step = NowWords.SayMilestone(NowWords.Words, milestone);

        Assert.Multiple(() =>
        {
            Assert.That(step.Title, Is.EqualTo("The night watcher."));
            Assert.That(step.Text, Is.EqualTo("A night watcher for a gate. Around 28 February 2027."));
        });
    }

    /// <summary>A description that already ends in a full stop doesn't get a second one.</summary>
    [Test]
    public void AMilestoneDetailEndingInAFullStop_ShowsOnlyOne()
    {
        var milestone = new Milestone(2, "The night watcher", "Around 28 February 2027", "A night watcher for a gate.");

        var step = NowWords.SayMilestone(NowWords.Words, milestone);

        Assert.That(step.Text, Is.EqualTo("A night watcher for a gate. Around 28 February 2027."));
    }

    /// <summary>A busy piece with these parts and this phase, the rest of it the same for every test.</summary>
    private static BusyItem Busy(int partsIn, int partsPlanned, WorkPhase? phase) =>
        new("F172", "What we are building", new DateOnly(2026, 11, 30), partsIn, partsPlanned, phase);
}
