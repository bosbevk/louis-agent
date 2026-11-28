using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Sidebars;

/// <summary>A sidebar's links to the site's own views, in one navigation landmark.</summary>
public partial class SideNav
{
    /// <summary>The links.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
