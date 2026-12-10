using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Transcripts;
using LouisAgent.Web.Evals.Components.Conversations;

namespace LouisAgent.Web.Evals.Tests.Components.Conversations;

/// <summary>
/// A turn's card hands its page's flip and undo handlers down to its marks, so a page that gives neither shows a
/// turn whose marks are all read-only: a fact, a criterion no one flipped and a flipped one.
/// </summary>
public class TurnCardTests
{
    /// <summary>With no handlers, no mark of the turn offers Flip or Undo or shows a note.</summary>
    [Test]
    public void ATurn_WithNoHandlers_ShowsNoFlipNorUndoNorANote()
    {
        using var ctx = new BunitContext();
        var card = ctx.Render<TurnCard>(parameters => parameters.Add(p => p.Number, 1).Add(p => p.Turn, Turn())
            .Add(p => p.Run, "20261123-131900-guide").Add(p => p.Conversation, "guide-walkthrough")
            .Add(p => p.Repeat, 1));

        Assert.That(card.FindAll(".check-line"), Has.Count.EqualTo(3));
        Assert.That(card.FindAll(".check-line.is-changed"), Has.Count.EqualTo(1));
        Assert.That(card.FindAll("[data-part=mark-flip]"), Is.Empty);
        Assert.That(card.FindAll("[data-part=mark-undo]"), Is.Empty);
        Assert.That(card.Markup, Does.Not.Contain("Your note"));
    }

    /// <summary>One turn with a fact, a criterion met and one missed that a person flipped, with a note.</summary>
    private static TurnRun Turn()
    {
        var transcript = new TurnTranscript("Next.", "Next up, packs, glowing below.", [], TimeSpan.FromSeconds(9));
        var flip = new Flip(new DateTimeOffset(2026, 11, 23, 14, 19, 0, TimeSpan.Zero), "The judge read the words.");
        return new TurnRun(transcript, [new Mark("used ShowPage", true, "Called.")],
        [
            new Mark("Moves to the next area", true, "From levels to packs."),
            new Mark("Lights the area it talks about", false, "The answer does not say the area is lit.")
            {
                Flip = flip
            }
        ], 0.0009m, "USD");
    }
}
