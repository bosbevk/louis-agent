using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace LouisAgent.Web.Controls.Dropdowns.Items;

/// <summary>
/// An item of a <see cref="Dropdown"/> that picks files: its icon and words, over Blazor's own file box, which opens
/// the browser's picker when the item is pressed.
/// </summary>
public partial class MenuFile
{
    /// <summary>What the item says.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";

    /// <summary>The icon's name in the theme's set; none draws none.</summary>
    [Parameter] public string? Icon { get; set; }

    /// <summary>Told the files the person picked.</summary>
    [Parameter] public EventCallback<InputFileChangeEventArgs> OnChange { get; set; }
}
