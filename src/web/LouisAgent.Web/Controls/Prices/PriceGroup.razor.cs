using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Prices;

/// <summary>
/// One group of a <see cref="PriceList"/>, such as a course: its title over its <see cref="PriceLine"/>s.
/// </summary>
public partial class PriceGroup
{
    /// <summary>The group's title.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>Its lines.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
