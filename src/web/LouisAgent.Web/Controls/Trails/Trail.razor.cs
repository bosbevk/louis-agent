using Microsoft.AspNetCore.Components;

namespace LouisAgent.Web.Controls.Trails;

/// <summary>
/// Steps as they happen, such as a subagent's tool calls, one under the other along a line; nested inside a step for
/// the work it handed on.
/// </summary>
public partial class Trail
{
    /// <summary>Whether this trail sits inside a step, drawn a little in and fainter.</summary>
    [Parameter] public bool Nested { get; set; }

    /// <summary>The trail's <see cref="TrailStep"/>s.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
