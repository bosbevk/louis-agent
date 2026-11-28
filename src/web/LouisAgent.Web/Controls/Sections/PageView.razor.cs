using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Sections;

/// <summary>
/// A page within a page, such as one page of a mocked website: named by its path, drawn always but hidden while
/// another shows, so whatever reads the page can still list its places. It opens with its heading, under a way back
/// when it has one. A site's own class gives it a look of its own.
/// </summary>
public partial class PageView
{
    /// <summary>The page's path, by which it is named.</summary>
    [Parameter, EditorRequired] public string Path { get; set; } = "";

    /// <summary>Whether it is the page showing.</summary>
    [Parameter] public bool Shown { get; set; }

    /// <summary>Its heading; none for a page without, such as a home page.</summary>
    [Parameter] public string? Heading { get; set; }

    /// <summary>A way back, over its heading; none for none.</summary>
    [Parameter] public RenderFragment? Back { get; set; }

    /// <summary>A site's own class for the page, for a look of its own; none for none.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>The page's words and sections.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Whether another page shows instead.</summary>
    private bool Hidden => !Shown;
}
