using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Site.Footer;

/// <summary>
/// One line of a site's footer, such as its name and rights, or a spaced row of its links; a site's own class gives
/// its links a look of their own.
/// </summary>
public partial class FooterLine
{
    /// <summary>The line's words and links.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Whether the line is a row of links, spaced apart and wrapping on a narrow screen.</summary>
    [Parameter] public bool Links { get; set; }

    /// <summary>A site's own class for the line, for a look of its own; none for none.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>The line's classes: a row of links in Bootstrap's spaced, wrapping flex, and the site's own.</summary>
    private string Classes => $"footer-line{RowClasses}{(Class is null ? "" : $" {Class}")}";

    /// <summary>A row of links' Bootstrap classes, spaced and wrapping; none for a plain line.</summary>
    private string RowClasses => Links ? " d-flex flex-wrap gap-4" : "";
}
