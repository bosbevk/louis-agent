using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Rows;

/// <summary>
/// One row of a list that is all one link, such as a conversation in a run: what comes first, such as its mark, its
/// lines, and a figure at its end. The open row is marked, for a screen reader too.
/// </summary>
public partial class RowLink
{
    /// <summary>Where the row goes.</summary>
    [Parameter, EditorRequired] public string Href { get; set; } = "";

    /// <summary>Whether it is the one open now.</summary>
    [Parameter] public bool Current { get; set; }

    /// <summary>What comes first, such as a mark; none for none.</summary>
    [Parameter] public RenderFragment? Start { get; set; }

    /// <summary>The row's first line, its name; none for none.</summary>
    [Parameter] public string? Heading { get; set; }

    /// <summary>What stands beside the heading, such as small pills; none for none.</summary>
    [Parameter] public RenderFragment? Beside { get; set; }

    /// <summary>The row's lines.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>What stands at its end, such as a figure; none for none.</summary>
    [Parameter] public RenderFragment? End { get; set; }

    /// <summary>The page's name for the row, so a page or a test can find it; none for none.</summary>
    [Parameter] public string? Part { get; set; }
}
