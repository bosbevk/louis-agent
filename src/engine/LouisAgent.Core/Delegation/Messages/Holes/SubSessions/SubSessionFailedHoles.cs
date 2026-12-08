namespace LouisAgent.Core.Delegation.Messages.Holes.SubSessions;

/// <summary>The agent whose sub-session failed, and why.</summary>
public sealed record SubSessionFailedHoles(string Agent, string Reason);
