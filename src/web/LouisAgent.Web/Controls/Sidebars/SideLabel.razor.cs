using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Sidebars;

/// <summary>A small heading over a group of a sidebar's list, with an action at its end where it has one.</summary>
public partial class SideLabel
{
    /// <summary>The heading.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>The action at its end, such as a press to add one; none for none.</summary>
    [Parameter] public RenderFragment? Action { get; set; }
}
