using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Menu;

/// <summary>One group of a <see cref="PageMenu"/>: its name small over its pages.</summary>
public partial class PageMenuGroup
{
    /// <summary>The group's name.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>Its pages' links.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
