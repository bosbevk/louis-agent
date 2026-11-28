using LouisAgent.Web.Controls.Dropdowns.Items;
using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Dropdowns;

/// <summary>
/// A menu that drops from its button: the button in the look of its kind, and the menu's parts, its
/// <see cref="MenuItem"/>s, <see cref="MenuHeader"/>s, <see cref="MenuDivider"/>s and <see cref="MenuText"/>s, in
/// the order the page gives them.
/// </summary>
/// <remarks>
/// Composite (Gang of Four), as <c>DataTable</c> and its columns are: the page writes the menu as it reads, part by
/// part, and Bootstrap's dropdown opens it, moves through its items with the arrow keys and closes it with Esc. Louis's
/// pick, over a list of item records the control draws and over one control per kind of menu.
/// </remarks>
/// <seealso href="https://getbootstrap.com/docs/5.3/components/dropdowns/">Bootstrap 5.3: dropdowns</seealso>
public partial class Dropdown
{
    /// <summary>Which button opens the menu.</summary>
    [Parameter] public ToggleKind Kind { get; set; } = ToggleKind.Quiet;

    /// <summary>What is on the button: an icon and its word, an initial, or nothing for the dots.</summary>
    [Parameter] public RenderFragment? Toggle { get; set; }

    /// <summary>What the button opens, said to a screen reader; needed where the button holds no words.</summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>What the button shows on a hover.</summary>
    [Parameter] public string? Title { get; set; }

    /// <summary>Whether the menu lines up with the button's end rather than its start.</summary>
    [Parameter] public bool End { get; set; }

    /// <summary>Whether the menu opens upwards, as one at the foot of the page does.</summary>
    [Parameter] public bool Up { get; set; }

    /// <summary>Whether the menu is placed against the window, so a list that scrolls can't cut it off.</summary>
    [Parameter] public bool Fixed { get; set; }

    /// <summary>The menu's parts.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The button's look for its kind.</summary>
    private string ToggleClasses => Kind switch
    {
        ToggleKind.Dots => "icon item-menu",
        ToggleKind.Avatar => "profile-button",
        ToggleKind.Meter => "usage-meter",
        ToggleKind.Tool => "tool-button",
        ToggleKind.ToolWords => "tool-button tool-button-label",
        _ => "header-button"
    };

    /// <summary>The wrapper's classes: Bootstrap's dropdown, opening upwards when asked.</summary>
    private string WrapperClasses => Up ? "dropdown dropup" : "dropdown";

    /// <summary>The menu's classes: its end, and the wider look an avatar's or a meter's menu takes.</summary>
    private string MenuClasses => "dropdown-menu" + (End ? " dropdown-menu-end" : "") + Kind switch
    {
        ToggleKind.Avatar => " profile-menu",
        ToggleKind.Meter => " usage-menu",
        _ => ""
    };

    /// <summary>Popper's setting that places the menu against the window, when asked.</summary>
    private string? PopperConfig => Fixed ? """{"strategy":"fixed"}""" : null;
}
