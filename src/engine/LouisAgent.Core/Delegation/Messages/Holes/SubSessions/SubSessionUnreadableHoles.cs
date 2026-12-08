namespace LouisAgent.Core.Delegation.Messages.Holes.SubSessions;

/// <summary>The agent whose reply couldn't be read, and what was wrong with it.</summary>
public sealed record SubSessionUnreadableHoles(string Agent, string Reason);
