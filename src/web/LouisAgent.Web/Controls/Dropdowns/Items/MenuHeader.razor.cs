using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Dropdowns.Items;

/// <summary>A small heading over a group of a <see cref="Dropdown"/>'s items, such as Language or Theme.</summary>
public partial class MenuHeader
{
    /// <summary>The heading.</summary>
    [Parameter, EditorRequired] public string Text { get; set; } = "";
}
