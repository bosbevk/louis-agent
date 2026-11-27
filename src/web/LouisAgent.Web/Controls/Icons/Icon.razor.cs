using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Icons;

/// <summary>
/// One of the theme's icons beside words, such as the globe before a language. Only a picture, so a screen reader
/// passes it by and reads the words.
/// </summary>
public partial class Icon
{
    /// <summary>The icon's name in the theme's set, such as <c>globe</c>.</summary>
    [Parameter, EditorRequired] public string Name { get; set; } = "";
}
