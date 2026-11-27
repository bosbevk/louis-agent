using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Layout;

/// <summary>One panel of a page, the theme's card: an optional small title over what it holds.</summary>
public partial class Panel
{
    /// <summary>The panel's small title; none for a panel without one.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>What the panel holds.</summary>
    [Parameter, EditorRequired] public RenderFragment ChildContent { get; set; } = null!;
}
