using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Figures;

/// <summary>
/// A small line of figures, such as what a chat cost so far, with the whole detail on a hover. A site may give its own
/// words instead of the line's.
/// </summary>
public partial class FigureLine
{
    /// <summary>The line's words.</summary>
    [Parameter] public string Text { get; set; } = "";

    /// <summary>The whole detail, shown on a hover.</summary>
    [Parameter] public string? Detail { get; set; }

    /// <summary>A site's own words, which stand instead of the line's.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
