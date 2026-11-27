using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Panels;

/// <summary>
/// A side panel's head: its title, how many things it holds, and its two ways to close: a press that hides it on a
/// wide screen, and Bootstrap's close for the offcanvas it becomes on a narrow one.
/// </summary>
/// <seealso href="https://getbootstrap.com/docs/5.3/components/offcanvas/">Bootstrap 5.3: offcanvas</seealso>
public partial class PanelHead
{
    /// <summary>The panel's title.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = "";

    /// <summary>How many things the panel holds; none or nought draws no count.</summary>
    [Parameter] public int? Count { get; set; }

    /// <summary>What the hide press says on a hover.</summary>
    [Parameter, EditorRequired] public string HideTitle { get; set; } = "";

    /// <summary>Told when the hide press is pressed.</summary>
    [Parameter] public EventCallback OnHide { get; set; }

    /// <summary>What the close press says to a screen reader.</summary>
    [Parameter, EditorRequired] public string CloseTitle { get; set; } = "";

    /// <summary>The id of the offcanvas the close press closes.</summary>
    [Parameter, EditorRequired] public string Offcanvas { get; set; } = "";
}
