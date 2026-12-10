using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Runs.Answers;
using LouisAgent.Web.Evals.Client;
using LouisAgent.Web.Evals.Components.Marks;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Evals.Tests.Components.Marks;

/// <summary>
/// A mark offers Flip only when its page gave a flip handler, and Undo and the flip's note only when it gave an undo
/// handler, so a page that gives neither shows every mark read-only, flipped or not.
/// </summary>
public class MarkLineTests
{
    private static readonly MarkPlace Place = new("20261123-131900-guide", "guide-walkthrough", 1, 1, 1);

    private static readonly Mark Criterion = new("Lights the area it talks about", false, "The answer does not say.");

    private static readonly Mark Flipped =
        Criterion with { Flip = new Flip(new DateTimeOffset(2026, 11, 23, 14, 19, 0, TimeSpan.Zero), "Read again.") };

    /// <summary>A fact with no handlers shows neither Flip nor Undo.</summary>
    [Test]
    public void AFact_WithNoHandlers_ShowsNoFlipNorUndo()
    {
        using var ctx = new BunitContext();
        var fact = new Mark("used ShowPage", true, "Called.");
        var line = ctx.Render<MarkLine>(parameters => parameters.Add(p => p.Mark, fact)
            .Add(p => p.Kind, MarkKind.Fact).Add(p => p.Place, Place));

        AssertReadOnly(line);
    }

    /// <summary>A criterion no one flipped, with no handlers, shows no Flip, though it knows its place.</summary>
    [Test]
    public void AnUnflippedCriterion_WithNoHandlers_ShowsNoFlip()
    {
        using var ctx = new BunitContext();
        var line = RenderCriterion(ctx, Criterion);

        Assert.That(line.FindAll("[data-part=mark-criterion]"), Has.Count.EqualTo(1));
        AssertReadOnly(line);
    }

    /// <summary>
    /// A flipped criterion with no handlers says only that a person overruled the judge, with what the judge said,
    /// and shows no Undo and no note.
    /// </summary>
    [Test]
    public void AFlippedCriterion_WithNoHandlers_SaysAPersonFlippedIt_AndShowsNoUndoNorTheNote()
    {
        using var ctx = new BunitContext();
        var line = RenderCriterion(ctx, Flipped);

        var mark = line.Find(".check-line.is-changed").TextContent;
        Assert.That(mark, Does.Contain("A person flipped this to met.")
            .And.Contain("The judge said not met, \"The answer does not say.\""));
        Assert.That(mark, Does.Not.Contain("You flipped"));
        AssertReadOnly(line);
    }

    /// <summary>The same criterion given a flip handler shows Flip.</summary>
    [Test]
    public void AnUnflippedCriterion_WithAFlipHandler_ShowsFlip()
    {
        using var ctx = new BunitContext();
        var line = RenderCriterion(ctx, Criterion,
            parameters => parameters.Add(p => p.OnFlip, EventCallback.Factory.Create<FlipAsk>(this, _ => { })));

        Assert.That(line.FindAll("[data-part=mark-flip]"), Has.Count.EqualTo(1));
    }

    /// <summary>The same flipped criterion given an undo handler shows Undo and the note.</summary>
    [Test]
    public void AFlippedCriterion_WithAnUndoHandler_ShowsUndoAndTheNote()
    {
        using var ctx = new BunitContext();
        var line = RenderCriterion(ctx, Flipped,
            parameters => parameters.Add(p => p.OnUndo, EventCallback.Factory.Create<MarkPlace>(this, _ => { })));

        Assert.That(line.FindAll("[data-part=mark-undo]"), Has.Count.EqualTo(1));
        Assert.That(line.Markup, Does.Contain("Your note: Read again."));
    }

    /// <summary>A criterion's line at its place, with whatever handlers the test adds.</summary>
    private static IRenderedComponent<MarkLine> RenderCriterion(BunitContext ctx, Mark mark,
        Action<ComponentParameterCollectionBuilder<MarkLine>>? handlers = null) =>
        ctx.Render<MarkLine>(parameters =>
        {
            parameters.Add(p => p.Mark, mark).Add(p => p.Kind, MarkKind.Criterion).Add(p => p.Place, Place);
            handlers?.Invoke(parameters);
        });

    /// <summary>The line offers no Flip, no Undo and no note.</summary>
    private static void AssertReadOnly(IRenderedComponent<MarkLine> line)
    {
        Assert.That(line.FindAll("[data-part=mark-flip]"), Is.Empty);
        Assert.That(line.FindAll("[data-part=mark-undo]"), Is.Empty);
        Assert.That(line.Markup, Does.Not.Contain("Your note"));
    }
}
