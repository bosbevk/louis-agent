using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Icons;

/// <summary>
/// A small press that is only its icon, such as copy or try again under a message. What it does is its title, which
/// the browser shows on a hover and a screen reader says.
/// </summary>
public partial class IconButton
{
    /// <summary>The icon's name in the theme's set, such as <c>copy</c>.</summary>
    [Parameter, EditorRequired] public string Icon { get; set; } = "";

    /// <summary>What the press does, in words.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>Told when it is pressed.</summary>
    [Parameter] public EventCallback OnClick { get; set; }
}
