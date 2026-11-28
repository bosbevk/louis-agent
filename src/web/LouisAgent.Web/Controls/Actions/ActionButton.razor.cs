using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Actions;

/// <summary>
/// A button that does something on the page, the theme's quiet button, with an icon from the frame's set.
/// </summary>
public partial class ActionButton
{
    /// <summary>What the button says.</summary>
    [Parameter, EditorRequired]
    public string Text { get; set; } = "";

    /// <summary>The frame's icon before the words, such as <c>refresh</c>; none for words alone.</summary>
    [Parameter]
    public string? Icon { get; set; }

    /// <summary>What a press does.</summary>
    [Parameter]
    public EventCallback OnClick { get; set; }

    /// <summary>Whether it can't be pressed now.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// What it does, on a hover and to a screen reader, where its words are only a sign; none for none.
    /// </summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>The page's name for this press, so a page or a test can find it; none for none.</summary>
    [Parameter]
    public string? Part { get; set; }
}
