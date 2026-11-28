using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Prose;

/// <summary>
/// A list in running text, such as what a will covers or an estate's steps: its items, each a <see cref="ListItem"/>,
/// numbered when their order matters and bulleted when it doesn't.
/// </summary>
public partial class ItemList
{
    /// <summary>Whether the order matters, so the items are numbered.</summary>
    [Parameter] public bool Numbered { get; set; }

    /// <summary>The items.</summary>
    [Parameter, EditorRequired] public RenderFragment? ChildContent { get; set; }
}
