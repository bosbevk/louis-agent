using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Actions;

/// <summary>A link to another place, drawn as the theme's quiet button, with an icon from the frame's set.</summary>
public partial class ActionLink
{
    /// <summary>What the link says.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Where it goes.</summary>
    [Parameter, EditorRequired] public string Href { get; set; } = "";

    /// <summary>The frame's icon before the words, such as <c>plus</c>; none for words alone.</summary>
    [Parameter] public string? Icon { get; set; }

    /// <summary>The page's name for the link, so a page or a test can find it; none for none.</summary>
    [Parameter] public string? Part { get; set; }
}
