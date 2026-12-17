using LouisAgent.Abstractions.Packs.Toolsets;

namespace LouisAgent.Core.Agent.Toolsets.Status;

/// <summary>
/// One reading of a toolset on this instance: the settings it lacks and what it says about itself. A toolset is
/// available when it lacks no setting and its reason doesn't say it is off.
/// </summary>
/// <param name="Missing">The settings the instance lacks for the toolset.</param>
/// <param name="Reason">What the toolset says about itself; null when it has nothing to say.</param>
public sealed record ToolsetStatus(IReadOnlyList<string> Missing, ToolsetReason? Reason)
{
    /// <summary>Whether a session can load the toolset now.</summary>
    public bool IsAvailable => Missing.Count == 0 && Reason is not { IsOff: true };
}
