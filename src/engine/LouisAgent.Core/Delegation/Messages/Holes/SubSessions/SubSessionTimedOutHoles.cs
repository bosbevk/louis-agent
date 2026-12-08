namespace LouisAgent.Core.Delegation.Messages.Holes.SubSessions;

/// <summary>The agent that didn't finish in time, and the minutes it had.</summary>
public sealed record SubSessionTimedOutHoles(string Agent, string Minutes);
