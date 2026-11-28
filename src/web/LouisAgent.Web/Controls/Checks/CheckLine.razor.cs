using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Checks;

/// <summary>
/// One checked line, such as a fact or a criterion an answer was marked against: its tick or cross, its text, a
/// quieter line of why, and what follows under it, such as a button to change the mark. A line a person changed is
/// set apart, with the first words of its why in the same colour.
/// </summary>
public partial class CheckLine
{
    /// <summary>The page's name for this line, so a page or a test can find it.</summary>
    [Parameter] public string? Part { get; set; }

    /// <summary>Whether it is met: a tick, or a cross and its text in the danger colour.</summary>
    [Parameter] public bool Met { get; set; }

    /// <summary>What the mark is, said to a screen reader.</summary>
    [Parameter, EditorRequired] public string Words { get; set; } = "";

    /// <summary>What was checked.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Whether what was checked is code, such as a tool's name, shown as code.</summary>
    [Parameter] public bool InCode { get; set; }

    /// <summary>The first words of the why, in the changed line's colour; none for none.</summary>
    [Parameter] public string? WhyLead { get; set; }

    /// <summary>Why it is marked so; none for none.</summary>
    [Parameter] public string? Why { get; set; }

    /// <summary>Whether a person changed the mark, which sets the line apart.</summary>
    [Parameter] public bool Changed { get; set; }

    /// <summary>What follows under the line.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The why after its first words, a space between them where there are both.</summary>
    private string? WhyAfterLead => WhyLead is not null && Why is not null ? $" {Why}" : Why;

    /// <summary>The line's classes: met or not, and changed.</summary>
    private string Classes => $"check-line d-flex gap-3 {MetClass}{(Changed ? " is-changed" : "")}";

    /// <summary>Met, or not met.</summary>
    private string MetClass => Met ? "is-met" : "is-not-met";
}
