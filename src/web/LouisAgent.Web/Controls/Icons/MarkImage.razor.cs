using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Icons;

/// <summary>
/// A mark drawn from a site's own file, such as a business's logo as an SVG in the site's <c>wwwroot</c>. It fills
/// the place it is put in, and a screen reader passes over it, since the name beside it already says whose it is.
/// </summary>
/// <remarks>
/// A site's own drawing is a file, drawn by this control (Louis's pick "SVG file + image control", 2026-11-28, over a
/// folder the no-HTML rule would skip and over a control that draws shapes from data), so no page holds an SVG.
/// It takes the site's own class, as ADR 0125 asks of every control, so a site gives a picture a one-off look in
/// its own partial: the landing's morning street is cropped around the guesthouse on a phone (Louis's pick "Crop
/// around the guesthouse", 2026-11-30).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: every page is configured framework components</seealso>
public partial class MarkImage
{
    /// <summary>The mark's file, from the site's root.</summary>
    [Parameter, EditorRequired] public string Src { get; set; } = "";

    /// <summary>The site's own classes for the mark's look, after the mark's own; none for none.</summary>
    [Parameter] public string? Class { get; set; }
}
