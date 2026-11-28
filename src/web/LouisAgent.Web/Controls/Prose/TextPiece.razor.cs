using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Prose;

/// <summary>
/// A piece of a line, named by its part, such as the town in a CV's line of where he lives, so a test or a script
/// can find what it holds; it has no look of its own.
/// </summary>
public partial class TextPiece
{
    /// <summary>The piece's name.</summary>
    [Parameter, EditorRequired] public string Part { get; set; } = "";

    /// <summary>What the piece holds.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
