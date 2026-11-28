using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Links;

/// <summary>
/// The foot of a page read in order: the page before on the left and the page after on the right, each a box with a
/// small word over its title, drawn only where there is one.
/// </summary>
public partial class TurnLinks
{
    /// <summary>What the two are, said to a screen reader.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The small word over the page before, such as Previous.</summary>
    [Parameter, EditorRequired] public string BeforeWord { get; set; } = "";

    /// <summary>The small word over the page after, such as Next.</summary>
    [Parameter, EditorRequired] public string AfterWord { get; set; } = "";

    /// <summary>The page before's title; none for none.</summary>
    [Parameter] public string? BeforeTitle { get; set; }

    /// <summary>Where the page before is.</summary>
    [Parameter] public string? BeforeHref { get; set; }

    /// <summary>The page after's title; none for none.</summary>
    [Parameter] public string? AfterTitle { get; set; }

    /// <summary>Where the page after is.</summary>
    [Parameter] public string? AfterHref { get; set; }
}
