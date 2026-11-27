using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Sidebars;

/// <summary>
/// A part that folds open, such as a sidebar's archived chats or its settings: its summary with an icon and how many
/// it holds, and what it holds, under the browser's own details.
/// </summary>
public partial class Disclosure
{
    /// <summary>The part's name, which the sheets style it by, such as <c>side-archive</c>.</summary>
    [Parameter, EditorRequired] public string Name { get; set; } = "";

    /// <summary>What the folded part says.</summary>
    [Parameter, EditorRequired] public string Summary { get; set; } = "";

    /// <summary>Its icon's name in the theme's set; none draws none.</summary>
    [Parameter] public string? Icon { get; set; }

    /// <summary>How many it holds; none draws no count.</summary>
    [Parameter] public int? Count { get; set; }

    /// <summary>What it holds.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
