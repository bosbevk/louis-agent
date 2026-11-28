using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Checks;

/// <summary>
/// A tick or a cross in the theme's colours for met and not met, with the words a screen reader says, so it is never
/// a colour alone.
/// </summary>
public partial class CheckMark
{
    /// <summary>Whether it is met: a tick, or a cross.</summary>
    [Parameter] public bool Met { get; set; }

    /// <summary>What it is, said to a screen reader.</summary>
    [Parameter, EditorRequired] public string Words { get; set; } = "";
}
