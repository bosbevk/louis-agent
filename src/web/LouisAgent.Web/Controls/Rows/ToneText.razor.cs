using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Rows;

/// <summary>
/// A few words in the colour of what they mean, such as a run's miss in the danger colour or a person's flip in the
/// theme's blue: on a line of their own, as a small pill beside a name, or as a figure in the monospace face.
/// </summary>
public partial class ToneText
{
    /// <summary>The words.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>What they mean, which says their colour.</summary>
    [Parameter] public Tone Tone { get; set; } = Tone.Plain;

    /// <summary>Whether they stand as a small pill, ringed in their colour.</summary>
    [Parameter] public bool Pill { get; set; }

    /// <summary>Whether they are a figure, in the monospace face.</summary>
    [Parameter] public bool Figure { get; set; }

    /// <summary>Whether they stand as a paragraph of their own, rather than among other words.</summary>
    [Parameter] public bool Line { get; set; }

    /// <summary>The page's name for them, so a page or a test can find them; none for none.</summary>
    [Parameter] public string? Part { get; set; }

    /// <summary>Whether they tell a change, such as Saved, so a screen reader reads them out as they change.</summary>
    [Parameter] public bool Status { get; set; }

    /// <summary>Their role for a screen reader: a status when they tell a change, else none.</summary>
    private string? Role => Status ? "status" : null;

    /// <summary>The words' classes: their tone, and whether a pill or a figure.</summary>
    private string Classes => $"tone-text {ToneClass}{(Pill ? " is-pill" : "")}{(Figure ? " is-figure" : "")}";

    /// <summary>The tone's class, one arm a tone (ADR 0051).</summary>
    private string ToneClass => Tone switch
    {
        Tone.Quiet => "is-quiet",
        Tone.Good => "is-good",
        Tone.Danger => "is-danger",
        Tone.Info => "is-info",
        _ => "is-plain"
    };
}
