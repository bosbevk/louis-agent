using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Search;

/// <summary>
/// A line among a <see cref="SearchDialog"/>'s results: a group's small heading, or that nothing was found.
/// </summary>
public partial class SearchLine
{
    /// <summary>What the line says.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Which line it is.</summary>
    [Parameter] public SearchLineKind Kind { get; set; }

    /// <summary>The line's look for its kind.</summary>
    private string Classes => Kind == SearchLineKind.Nothing ? "search-none" : "search-group";
}
