using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Explorer;

/// <summary>
/// One level of a tree: its folders and files, each a <see cref="TreeFolder"/> or a <see cref="TreeFile"/>.
/// </summary>
public partial class TreeList
{
    /// <summary>The level's folders and files.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
