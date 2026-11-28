using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Links;

/// <summary>
/// A link drawn as a small chip with an arrow out, such as one to a doc, opened beside the page so the reader keeps
/// their place.
/// </summary>
public partial class ChipLink
{
    /// <summary>Where it goes.</summary>
    [Parameter, EditorRequired] public string Href { get; set; } = "";

    /// <summary>What it says.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
