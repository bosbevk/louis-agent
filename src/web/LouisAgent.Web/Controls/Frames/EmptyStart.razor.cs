using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Frames;

/// <summary>
/// The start of an empty chat or of a page with nothing else on it: its title, a few lines that type out one after
/// another where a theme shows them, as a retro boot screen does, a hint, and the message box under them. A page with
/// no landmark of its own takes it as its main.
/// </summary>
public partial class EmptyStart
{
    /// <summary>The start's title; empty for a start that is only a quiet line.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>The lines that type out in turn, the last with a cursor after it; none for none.</summary>
    [Parameter] public IReadOnlyList<string> Lines { get; set; } = [];

    /// <summary>The hint under the title, such as what to ask or the way back.</summary>
    [Parameter] public RenderFragment? Hint { get; set; }

    /// <summary>The message box, under the rest; none for a page with nothing to send.</summary>
    [Parameter] public RenderFragment? Composer { get; set; }

    /// <summary>Whether the start is the page's main landmark, on a page that has none.</summary>
    [Parameter] public bool Main { get; set; }

    /// <summary>A site's own class beside the start's, for a look of its own.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>The start's classes, with the site's own.</summary>
    private string Classes => Class is null ? "empty" : $"empty {Class}";

    /// <summary>The main landmark's role, on a page with none of its own.</summary>
    private string? Role => Main ? "main" : null;

    /// <summary>A line's turn to type out: its place among the lines.</summary>
    private static string TurnOf(int at) => $"--i:{at}";

    /// <summary>Whether a line is the last, which the cursor follows.</summary>
    private bool IsLast(int at) => at == Lines.Count - 1;
}
