namespace LouisAgent.Orchestrator.Messages.Holes.FixRequests;

/// <summary>Why the repository couldn't be brought back to main for a new fix.</summary>
public sealed record FixCannotStartHoles(string Reason);
