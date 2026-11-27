using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Shells;

/// <summary>
/// An app's whole frame, such as a chat's: below the large breakpoint a bar that opens the sidebar, shows the logo
/// and starts a new one; the sidebar with a handle that resizes it; the main column; what lies over the page, such as
/// a search; and the side panel, Bootstrap's offcanvas below the extra-large breakpoint.
/// </summary>
/// <remarks>
/// The frame's parts keep the names its sheets lay it out by (<c>app</c>, <c>topbar</c>, <c>resizer</c>,
/// <c>conversation</c>, <c>work</c>), and the shell's script resizes the sidebar by them.
/// </remarks>
/// <seealso href="https://getbootstrap.com/docs/5.3/components/offcanvas/#responsive">Bootstrap 5.3: responsive offcanvas</seealso>
public partial class AppShell
{
    /// <summary>What the phone bar's menu press says to a screen reader.</summary>
    [Parameter, EditorRequired] public string MenuLabel { get; set; } = "";

    /// <summary>What its new press says to a screen reader.</summary>
    [Parameter, EditorRequired] public string NewLabel { get; set; } = "";

    /// <summary>Told when its new press is pressed.</summary>
    [Parameter] public EventCallback OnNew { get; set; }

    /// <summary>The logo in the phone bar.</summary>
    [Parameter] public RenderFragment? Logo { get; set; }

    /// <summary>What the sidebar's resize handle says on a hover.</summary>
    [Parameter, EditorRequired] public string ResizeTitle { get; set; } = "";

    /// <summary>The sidebar, whose id the phone bar's menu opens.</summary>
    [Parameter] public RenderFragment? Sidebar { get; set; }

    /// <summary>The main column.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>What lies over the page, such as a search window and a toast.</summary>
    [Parameter] public RenderFragment? Overlays { get; set; }

    /// <summary>The side panel's id.</summary>
    [Parameter, EditorRequired] public string PanelId { get; set; } = "";

    /// <summary>What the side panel is, said to a screen reader.</summary>
    [Parameter, EditorRequired] public string PanelLabel { get; set; } = "";

    /// <summary>The side panel.</summary>
    [Parameter] public RenderFragment? Panel { get; set; }
}
