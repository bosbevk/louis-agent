using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Frames;

/// <summary>
/// A page's bar from the large breakpoint up, such as a chat's: a press that shows the sidebar while it is hidden,
/// the page's heading, and its actions; and, where the page has a side panel, its two toggles: one that hides and
/// shows it on a wide screen, and one that opens it as Bootstrap's offcanvas on a narrower one.
/// </summary>
/// <seealso href="https://getbootstrap.com/docs/5.3/components/offcanvas/">Bootstrap 5.3: offcanvas</seealso>
public partial class TopBar
{
    /// <summary>What the press that shows the hidden sidebar says.</summary>
    [Parameter, EditorRequired] public string ShowSidebarTitle { get; set; } = "";

    /// <summary>Told when that press is pressed.</summary>
    [Parameter] public EventCallback OnShowSidebar { get; set; }

    /// <summary>The page's heading: its title and what sits beside it.</summary>
    [Parameter] public RenderFragment? Heading { get; set; }

    /// <summary>The bar's actions, after the panel's toggles.</summary>
    [Parameter] public RenderFragment? Actions { get; set; }

    /// <summary>The side panel's name on its toggles; none draws no toggles.</summary>
    [Parameter] public string? PanelText { get; set; }

    /// <summary>The toggles' icon in the theme's set.</summary>
    [Parameter] public string PanelIcon { get; set; } = "";

    /// <summary>What the toggles say on a hover.</summary>
    [Parameter] public string? PanelTitle { get; set; }

    /// <summary>The id of the offcanvas the narrow toggle opens.</summary>
    [Parameter] public string Panel { get; set; } = "";

    /// <summary>Told when the wide toggle is pressed.</summary>
    [Parameter] public EventCallback OnTogglePanel { get; set; }
}
