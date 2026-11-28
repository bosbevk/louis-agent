using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Links;

/// <summary>
/// One step of <see cref="Breadcrumbs"/>: a link to where it names, or the page itself, with no link.
/// </summary>
public partial class Crumb
{
    /// <summary>What it names.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Where it goes; none for the page itself.</summary>
    [Parameter] public string? Href { get; set; }
}
