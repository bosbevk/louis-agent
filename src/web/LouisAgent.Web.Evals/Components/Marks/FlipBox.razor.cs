using LouisAgent.Web.Evals.Words;
using LouisAgent.Web.Evals.Words.Parts;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Evals.Components.Marks;

/// <summary>
/// The box that flips a criterion's mark: it asks for the other answer, takes a one-line note if the person wants to
/// give one, and hands both up. It sends nothing itself; the page does, then reads the run again (ADR 0042).
/// </summary>
/// <remarks>
/// A part of the page under its mark, not a dialog: a flip is put back with one press, so it asks with no modal
/// (Nielsen Norman Group: confirm only what has serious consequences). State down, events up: the note is the box's
/// own until it is handed up.
/// </remarks>
/// <seealso href="https://www.nngroup.com/articles/confirmation-dialog/">NN/g: confirmation dialogs</seealso>
public partial class FlipBox
{
    /// <summary>The most letters a note takes: one line.</summary>
    private const int NoteLimit = 200;

    private string? _note;

    /// <summary>Whether the flip makes the mark met, which names the question and the button.</summary>
    [Parameter, EditorRequired]
    public bool ToMet { get; set; }

    /// <summary>Hands up the note, or none when it was left empty.</summary>
    [Parameter]
    public EventCallback<string?> OnFlip { get; set; }

    /// <summary>Closes the box, sending nothing.</summary>
    [Parameter]
    public EventCallback OnClose { get; set; }

    /// <summary>What the flip does, which names the button.</summary>
    private string FlipTo => EvalsWords.Words[ToMet ? EvalsPart.FlipToMet : EvalsPart.FlipToNotMet];

    /// <summary>The box's question: what the flip does, asked.</summary>
    private string FlipQuestion => $"{FlipTo}?";

    /// <summary>What a flip counts for, under the note.</summary>
    private static string Counts => EvalsWords.Words[EvalsPart.FlipCounts];

    /// <summary>The note's label, and its empty face.</summary>
    private static string NoteLabel => EvalsWords.Words[EvalsPart.FlipNoteLabel];

    /// <summary>The button that closes the box, sending nothing.</summary>
    private static string DontFlip => EvalsWords.Words[EvalsPart.DontFlip];

    /// <summary>Hands up the note, tidied, or none when it was left empty.</summary>
    private Task FlipAsync() => OnFlip.InvokeAsync(string.IsNullOrWhiteSpace(_note) ? null : _note.Trim());
}
