using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Frames;

/// <summary>
/// The title in a <see cref="TopBar"/>, such as a chat's: cut short where it is long, its whole on a hover, and quiet
/// when it only holds a place, as a new chat's does.
/// </summary>
public partial class BarTitle
{
    /// <summary>The title.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>Whether it only holds a place, drawn quieter.</summary>
    [Parameter] public bool Quiet { get; set; }
}
