using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Explorer;

/// <summary>
/// A workspace tool's side list: its top, what it is on, such as the current branch, with why on a hover and a
/// button that reads it again, then what it holds, one part under another.
/// </summary>
public partial class SidePane
{
    /// <summary>What the list is on.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>On a hover: what the title means.</summary>
    [Parameter] public string? Hint { get; set; }

    /// <summary>The refresh button's words on a hover and to a screen reader.</summary>
    [Parameter, EditorRequired] public string RefreshTitle { get; set; } = "";

    /// <summary>Whether it is reading, so the button waits.</summary>
    [Parameter] public bool Busy { get; set; }

    /// <summary>Told when the refresh button is pressed.</summary>
    [Parameter] public EventCallback OnRefresh { get; set; }

    /// <summary>What the list holds, under its top.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
