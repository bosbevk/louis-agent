using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Shells;

/// <summary>The tab at the main column's edge that slides the side panel in below the large breakpoint.</summary>
public partial class PanelTab
{
    /// <summary>The tab's words.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>What it says on a hover.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>The id of the panel it opens.</summary>
    [Parameter, EditorRequired] public string Panel { get; set; } = "";
}
