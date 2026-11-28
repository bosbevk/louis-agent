using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Rows;

/// <summary>
/// One change in a list of them: its sign, such as a plus for what was added, what happened, and a quieter line of
/// why, a rule above each.
/// </summary>
public partial class SignedRow
{
    /// <summary>The change's sign, a letter or two; none for a row that is only what happened and why.</summary>
    [Parameter] public string? Sign { get; set; }

    /// <summary>What happened.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Why, or what it was about; none for none.</summary>
    [Parameter] public string? Why { get; set; }

    /// <summary>The page's name for the row, so a page or a test can find it; none for none.</summary>
    [Parameter] public string? Part { get; set; }
}
