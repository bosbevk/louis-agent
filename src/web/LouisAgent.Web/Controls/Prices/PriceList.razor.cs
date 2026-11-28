using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Prices;

/// <summary>
/// A list of prices as a printed menu sets it, such as a restaurant's: its <see cref="PriceGroup"/>s side by side
/// where there is room. A site's own class gives it a look of its own.
/// </summary>
public partial class PriceList
{
    /// <summary>The groups.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>A site's own class for the list, for a look of its own; none for none.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>The list's classes, with the site's own.</summary>
    private string Classes => Class is null ? "price-list" : $"price-list {Class}";
}
