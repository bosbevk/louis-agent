using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Dropdowns.Items;

/// <summary>
/// One thing a <see cref="Dropdown"/> does: a press, or a link when it has an address, its icon before its words, a
/// tick when it is the one chosen, and the theme's danger colour for what can't be undone.
/// </summary>
public partial class MenuItem
{
    /// <summary>What the item says.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>The icon's name in the theme's set; none draws none.</summary>
    [Parameter] public string? Icon { get; set; }

    /// <summary>Where the item goes; none makes it a press.</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>Told when the press is pressed.</summary>
    [Parameter] public EventCallback OnClick { get; set; }

    /// <summary>Whether this is the one chosen, such as the language spoken now.</summary>
    [Parameter] public bool Active { get; set; }

    /// <summary>Whether it does what can't be undone, such as deleting.</summary>
    [Parameter] public bool Danger { get; set; }

    /// <summary>The item's classes: Bootstrap's item, chosen or dangerous.</summary>
    private string Classes => "dropdown-item" + (Active ? " active" : "") + (Danger ? " danger" : "");

    /// <summary>What the chosen item says to a screen reader, as Bootstrap asks; none for the rest.</summary>
    private string? Current => Active ? "true" : null;
}
