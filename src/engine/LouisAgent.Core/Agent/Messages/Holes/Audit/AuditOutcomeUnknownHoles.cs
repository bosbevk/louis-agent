namespace LouisAgent.Core.Agent.Messages.Holes.Audit;

/// <summary>The tool whose call may have changed something, though the audit lost what became of it.</summary>
public sealed record AuditOutcomeUnknownHoles(string Tool);
