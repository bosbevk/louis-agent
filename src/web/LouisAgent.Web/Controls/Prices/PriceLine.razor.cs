using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Prices;

/// <summary>
/// One line of a <see cref="PriceGroup"/>, set as a printed menu sets it: its name, a dotted leader running to its
/// price, and any words about it quiet under them.
/// </summary>
public partial class PriceLine
{
    /// <summary>What is priced.</summary>
    [Parameter, EditorRequired] public string Name { get; set; } = "";

    /// <summary>Its price, as it is shown.</summary>
    [Parameter, EditorRequired] public string Price { get; set; } = "";

    /// <summary>Words about it, under its name; none for none.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
