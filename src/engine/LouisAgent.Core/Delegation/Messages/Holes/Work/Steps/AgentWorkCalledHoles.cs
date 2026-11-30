namespace LouisAgent.Core.Delegation.Messages.Holes.Work.Steps;

/// <summary>The tool the agent called, and what it sent.</summary>
public sealed record AgentWorkCalledHoles(string? Tool, string Input);
