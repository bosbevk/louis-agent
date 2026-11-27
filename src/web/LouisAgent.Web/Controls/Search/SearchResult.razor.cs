using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Search;

/// <summary>
/// One result in a <see cref="SearchDialog"/>: its icon, its title, a snippet of where the words were found, and a
/// small tag, marked while it is the one the keys have chosen.
/// </summary>
public partial class SearchResult
{
    /// <summary>The icon's name in the theme's set.</summary>
    [Parameter, EditorRequired] public string Icon { get; set; } = "";

    /// <summary>The result's title.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>Where the words were found, in short; none for none.</summary>
    [Parameter] public string? Snippet { get; set; }

    /// <summary>A small tag at the result's end, such as that it is archived; none for none.</summary>
    [Parameter] public string? Tag { get; set; }

    /// <summary>Whether the keys have chosen this result.</summary>
    [Parameter] public bool Selected { get; set; }

    /// <summary>Told when the result is pressed.</summary>
    [Parameter] public EventCallback OnClick { get; set; }

    /// <summary>Told when the pointer comes over it, so the keys' choice follows the pointer.</summary>
    [Parameter] public EventCallback OnHover { get; set; }
}
