using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Sections;

/// <summary>
/// A part of a page with its photo, such as a business's rooms: its heading and its words beside its photo, and its
/// cards in a row under both. It is named by its place on the page, so an agent can show it; a site's own class
/// gives it a look of its own.
/// </summary>
public partial class PhotoSection
{
    /// <summary>The section's heading, which also names its photo.</summary>
    [Parameter, EditorRequired] public string Heading { get; set; } = "";

    /// <summary>Its photo's address; none for a section of words alone.</summary>
    [Parameter] public string? Photo { get; set; }

    /// <summary>Its place on the page, by which an agent shows it; none for none.</summary>
    [Parameter] public string? Place { get; set; }

    /// <summary>A site's own classes for the section, for a look of its own; none for none.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>Its words.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Its cards, under its words and photo; none for none.</summary>
    [Parameter] public RenderFragment? Cards { get; set; }

    /// <summary>The section's other classes: whether it has a photo, and the site's own.</summary>
    private string Extra => $"{(Photo is null ? "" : "has-photo ")}{Class}".Trim();
}
