using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Layout;

/// <summary>
/// An area's link in the admin's sidebar: its icon from the frame's set and its words, lit while its page is open.
/// </summary>
public partial class SideLink
{
    /// <summary>What the link says.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Where it goes.</summary>
    [Parameter, EditorRequired] public string Href { get; set; } = "";

    /// <summary>The frame's icon before the words, such as <c>coin</c>.</summary>
    [Parameter, EditorRequired] public string Icon { get; set; } = "";
}
