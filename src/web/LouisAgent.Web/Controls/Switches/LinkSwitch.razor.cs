using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Switches;

/// <summary>
/// A pill of links to pick one of a few views of the same thing, such as a conversation's repeats, each a
/// <see cref="SwitchLink"/>, the open one filled.
/// </summary>
/// <remarks>
/// Composite, as the menus are (Louis's pick for them): the switch holds its links as children, so a link can carry
/// its own mark beside its words without the switch knowing what the mark is.
/// </remarks>
public partial class LinkSwitch
{
    /// <summary>What the switch picks among, said to a screen reader.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>Its links.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
