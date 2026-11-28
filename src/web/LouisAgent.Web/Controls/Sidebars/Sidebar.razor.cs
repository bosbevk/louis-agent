using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Sidebars;

/// <summary>
/// A page's sidebar: its brand at the top with a press that hides it on a wide screen and Bootstrap's close for the
/// offcanvas it becomes below the large breakpoint, then what the page puts in it, and its foot.
/// </summary>
/// <seealso href="https://getbootstrap.com/docs/5.3/components/offcanvas/#responsive">Bootstrap 5.3: responsive offcanvas</seealso>
public partial class Sidebar
{
    /// <summary>The sidebar's id, which its close names.</summary>
    [Parameter, EditorRequired] public string Id { get; set; } = "";

    /// <summary>What the sidebar is, said to a screen reader.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = "";

    /// <summary>The site's brand, linking home.</summary>
    [Parameter] public RenderFragment? Brand { get; set; }

    /// <summary>A short line under the brand, such as what the site is; none for none.</summary>
    [Parameter] public string? Tagline { get; set; }

    /// <summary>The brand's link's title.</summary>
    [Parameter] public string? BrandTitle { get; set; }

    /// <summary>What the hide press says.</summary>
    [Parameter, EditorRequired] public string HideTitle { get; set; } = "";

    /// <summary>Told when the hide press is pressed.</summary>
    [Parameter] public EventCallback OnHide { get; set; }

    /// <summary>What the close press says to a screen reader.</summary>
    [Parameter, EditorRequired] public string CloseTitle { get; set; } = "";

    /// <summary>What the sidebar holds between its top and its foot.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>What sits at its foot.</summary>
    [Parameter] public RenderFragment? Footer { get; set; }
}
