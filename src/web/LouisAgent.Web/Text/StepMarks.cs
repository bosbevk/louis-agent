using LouisAgent.Web.Chats;
using LouisAgent.Web.Controls.Trails;

namespace LouisAgent.Web.Text;

/// <summary>
/// Where one step of a subagent or lookup agent stands: still waiting, failed, or done, and the sign beside it.
/// </summary>
/// <remarks>
/// A switch on the step's shape, one arm per case read like a table, instead of a ternary inside a ternary in the
/// markup; kept out of the component so it has its own tests. The signs are the trail's own, asked of
/// <see cref="TrailMarks"/>, so they live in one place.
/// </remarks>
public static class StepMarks
{
    /// <summary>Where the step stands, by its result.</summary>
    public static TrailState StateOf(Block step) => step switch
    {
        { ToolResult: null } => TrailState.Waiting,
        { ToolFailed: true } => TrailState.Failed,
        _ => TrailState.Done
    };

    /// <summary>The sign beside the step: dots while it waits, a cross when it failed, a tick when it's done.</summary>
    public static string MarkOf(Block step) => TrailMarks.Of(StateOf(step));
}
