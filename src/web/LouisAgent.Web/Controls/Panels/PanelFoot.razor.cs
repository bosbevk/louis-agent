using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Panels;

/// <summary>
/// A side panel's foot: its figures spread across it, such as what a chat and its subagents cost, side by side and
/// not added up, each with its whole detail on a hover.
/// </summary>
public partial class PanelFoot
{
    /// <summary>The figures, in the order shown.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<FootFigure> Figures { get; set; } = [];
}
