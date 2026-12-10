using LouisAgent.Evals.Contracts.Api;
using LouisAgent.Evals.Contracts.Grading;
using LouisAgent.Evals.Contracts.Runs.Answers;
using LouisAgent.Web.Evals.Client;
using LouisAgent.Web.Evals.Words;
using LouisAgent.Web.Evals.Words.Parts;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Evals.Components.Marks;

/// <summary>
/// One mark of a turn: a fact reads as code, a criterion carries the judge's line of why, and a flipped one says what
/// it was flipped to and what the judge said. It offers Flip, Undo and the flip's note only to a page that handles
/// them, so a page that hands down neither shows every mark read-only.
/// </summary>
/// <remarks>
/// State down, events up: the line holds only whether its box is open, and hands a flip or an undo up to the page,
/// which sends it and reads the run again, so the mark shown is always the one the run keeps (ADR 0042). Its tick
/// is the answer that counts, the mark's own <see cref="Mark.CountsAsMet" /> (ADR 0123).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0042-the-web-shows-the-live-results.md">ADR 0042: the web shows the live results</seealso>
public partial class MarkLine
{
    private bool _asking;

    /// <summary>The mark.</summary>
    [Parameter, EditorRequired]
    public Mark Mark { get; set; } = null!;

    /// <summary>Whether it is a fact or a criterion.</summary>
    [Parameter, EditorRequired]
    public MarkKind Kind { get; set; }

    /// <summary>Where a criterion's mark is in its run, so it can be flipped; none draws no Flip and no Undo.</summary>
    [Parameter]
    public MarkPlace? Place { get; set; }

    /// <summary>Hands up a flip of this mark, with its note; none draws no Flip.</summary>
    [Parameter]
    public EventCallback<FlipAsk> OnFlip { get; set; }

    /// <summary>Hands up an undo of this mark's flip; none draws no Undo and no note.</summary>
    [Parameter]
    public EventCallback<MarkPlace> OnUndo { get; set; }

    /// <summary>
    /// The runs the judge of this mark's run marked, so a flipped mark says how often it was flipped lately; or none.
    /// </summary>
    [Parameter]
    public RunHistory? History { get; set; }

    /// <summary>
    /// "You flipped this criterion in 2 of the last 8 runs. A criterion you keep flipping…": its runs' own tallies,
    /// said only once it was flipped in one.
    /// </summary>
    private string? Lately
    {
        get
        {
            if (History is null) return null;
            if (History.TallyMissedMost(RunHistory.Recent).FirstOrDefault(tally => tally.Text == Mark.Text) is not
                { Flipped: > 0 } tally) return null;

            int runs = History.FindLastFinished(RunHistory.Recent).Count;
            string flipped = EvalsWords.Fill(EvalsPart.FlippedLately, tally.Flipped, runs);
            return $"{flipped} {EvalsWords.Words[EvalsPart.KeepFlipping]}";
        }
    }

    /// <summary>A person on this page can flip the mark: it has a place and the page handles a flip.</summary>
    private bool CanFlip => Place is not null && OnFlip.HasDelegate;

    /// <summary>A person on this page can undo the flip: it has a place and the page handles an undo.</summary>
    private bool CanUndo => Place is not null && OnUndo.HasDelegate;

    /// <summary>Why a fact is marked so: code checked it.</summary>
    private static string FactInCode => EvalsWords.Words[EvalsPart.FactInCode];

    /// <summary>The press that opens the flip's box.</summary>
    private static string FlipWord => EvalsWords.Words[EvalsPart.Flip];

    /// <summary>The press that puts the judge's answer back.</summary>
    private static string UndoTheFlip => EvalsWords.Words[EvalsPart.UndoTheFlip];

    /// <summary>The judge's line of why, for a mark no one flipped.</summary>
    private string TheJudge => EvalsWords.Fill(EvalsPart.TheJudge, Mark.Reason);

    /// <summary>
    /// What a flipped mark was flipped to: yours where you can undo it, and only that a person did where you can't.
    /// </summary>
    private string FlippedTo =>
        EvalsWords.Fill(CanUndo ? EvalsPart.FlippedTo : EvalsPart.APersonFlippedTo, MetWords(!Mark.Met));

    /// <summary>What the judge said before the flip, and why.</summary>
    private string JudgeSaid => EvalsWords.Fill(EvalsPart.JudgeSaid, MetWords(Mark.Met), Mark.Reason);

    /// <summary>The person's note on a flip.</summary>
    private static string NoteOf(string note) => EvalsWords.Fill(EvalsPart.YourNote, note);

    /// <summary>Met or not met, in the evals' words.</summary>
    private static string MetWords(bool met) => EvalsWords.Words[met ? EvalsPart.Met : EvalsPart.NotMet];

    /// <summary>Opens the flip's box.</summary>
    private void Open() => _asking = true;

    /// <summary>Closes the flip's box, sending nothing.</summary>
    private void Close() => _asking = false;

    /// <summary>Closes the box and hands the flip up.</summary>
    private Task FlipAsync(string? note)
    {
        _asking = false;
        var ask = new FlipAsk(Place!, note);
        return OnFlip.InvokeAsync(ask);
    }

    /// <summary>Hands the undo up.</summary>
    private Task UndoAsync() => OnUndo.InvokeAsync(Place!);
}
