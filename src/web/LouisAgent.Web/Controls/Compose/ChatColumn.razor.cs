using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Compose;

/// <summary>
/// A chat in a column, such as a business's agent in its widget: its conversation, scrolling, then a line over the
/// message box, such as a way back, and the box at its foot. A site's own class gives it a look of its own.
/// </summary>
public partial class ChatColumn
{
    /// <summary>The conversation, with whatever stands beside it, such as a notice.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>A line over the message box; none for none.</summary>
    [Parameter] public RenderFragment? Aside { get; set; }

    /// <summary>The message box.</summary>
    [Parameter, EditorRequired] public RenderFragment? MessageBox { get; set; }

    /// <summary>A site's own class for the column, for a look of its own; none for none.</summary>
    [Parameter] public string? Class { get; set; }
}
