namespace LouisAgent.Core.Delegation.Messages.Holes.SubSessions;

/// <summary>The agent whose peer refused to open its child, the status it answered and why.</summary>
public sealed record SubSessionRefusedHoles(string Agent, int Status, string Reason);
