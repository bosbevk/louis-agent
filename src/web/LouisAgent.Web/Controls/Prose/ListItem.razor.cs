using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Prose;

/// <summary>One item of an <see cref="ItemList"/>, in words.</summary>
public partial class ListItem
{
    /// <summary>The item's words.</summary>
    [Parameter, EditorRequired] public RenderFragment? ChildContent { get; set; }
}
