namespace LouisAgent.Core.Hosting.Messages.Holes.Audit;

/// <summary>How many calls a gone process left open, which recovery at start ended as unknown.</summary>
public sealed record AuditCallsRecoveredUnknownHoles(int Count);
