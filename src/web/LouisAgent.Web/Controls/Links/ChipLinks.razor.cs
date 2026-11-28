using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Links;

/// <summary>
/// A row of <see cref="ChipLink"/>s a section ends with, together under one name a screen reader says, wrapping on a
/// narrow screen.
/// </summary>
public partial class ChipLinks
{
    /// <summary>What the links are, said to a screen reader.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The links.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
