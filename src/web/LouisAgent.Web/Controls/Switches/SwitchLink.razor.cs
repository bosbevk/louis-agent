using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Switches;

/// <summary>
/// One link of a <see cref="LinkSwitch"/>: where it goes, what it says, and whether it is the open one.
/// </summary>
public partial class SwitchLink
{
    /// <summary>Where it goes.</summary>
    [Parameter, EditorRequired] public string Href { get; set; } = "";

    /// <summary>Whether it is the view open now.</summary>
    [Parameter] public bool Current { get; set; }

    /// <summary>What it says, and any mark beside it.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
