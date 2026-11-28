using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Frames;

/// <summary>
/// A part of a frame that scrolls on its own, such as a chat's messages. Its names are the ones the frame's sheets
/// style it by; its element is handed to the page's script, which scrolls it.
/// </summary>
public partial class ScrollArea
{
    /// <summary>The area's name, which the frame's sheets style it by, such as <c>messages</c>.</summary>
    [Parameter, EditorRequired] public string Name { get; set; } = "";

    /// <summary>
    /// One more name a page gives it, such as a widget's own list, or that it is hidden; none for none.
    /// </summary>
    [Parameter] public string? Also { get; set; }

    /// <summary>What the area holds.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The area on the page, for the script that scrolls it.</summary>
    public ElementReference Element { get; private set; }

    /// <summary>The area's names.</summary>
    private string Classes => Also is null ? Name : $"{Name} {Also}";
}
