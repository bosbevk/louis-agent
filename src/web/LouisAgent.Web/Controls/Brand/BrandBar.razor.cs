using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Brand;

/// <summary>
/// A business's brand in a bar, such as its head or its foot: its mark, its name with its tagline under it, and what
/// follows it, such as its pages' buttons. A site's own class gives the bar a look of its own.
/// </summary>
public partial class BrandBar
{
    /// <summary>The business's name.</summary>
    [Parameter, EditorRequired] public string Name { get; set; } = "";

    /// <summary>Its tagline, under its name; none for none.</summary>
    [Parameter] public string? Tagline { get; set; }

    /// <summary>Its mark, before its name; none for none.</summary>
    [Parameter] public RenderFragment? Mark { get; set; }

    /// <summary>A site's own class for the bar, for a look of its own; none for none.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>What follows the brand, such as its pages' buttons and its facts.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
