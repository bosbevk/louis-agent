using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Widget.Pieces;

/// <summary>
/// A chat's panel, such as the agent's on a mocked business's website: a head with the agent's mark, a live dot, its
/// label, a small tag such as Live, and the chat window's own buttons, which fold the panel to its head or spread it
/// wide; the chat under it. A site's own class gives it a look of its own.
/// </summary>
public partial class ChatPanel
{
    /// <summary>The agent's label in the head.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The agent's mark, before its label; none for none.</summary>
    [Parameter] public RenderFragment? Mark { get; set; }

    /// <summary>A small tag after the label, such as Live; none for none.</summary>
    [Parameter] public string? Tag { get; set; }

    /// <summary>A site's own class for the panel, for a look of its own; none for none.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>The chat.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Folded, normal or spread wide, as the window's buttons set it.</summary>
    private ChatWindowSize Size { get; set; } = ChatWindowSize.Normal;
}
