using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Links;

/// <summary>
/// A link in running words, such as a table's cell: its text and where it goes; a link away from the site opens in a
/// new tab and tells the other site nothing of where it came from.
/// </summary>
public partial class PlainLink
{
    /// <summary>The link's words.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Where it goes.</summary>
    [Parameter, EditorRequired] public string Href { get; set; } = "";

    /// <summary>Whether it opens in a new tab, as a link away from the site does.</summary>
    [Parameter] public bool NewTab { get; set; }

    /// <summary>The page's name for the link, so a page or a test can find it; none for none.</summary>
    [Parameter] public string? Part { get; set; }
}
