using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Layout;

/// <summary>One part of a <see cref="Grid"/>: Bootstrap's column, holding whatever the page puts in it.</summary>
public partial class GridCell
{
    /// <summary>What the cell holds.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
