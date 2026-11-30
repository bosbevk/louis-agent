namespace LouisAgent.Core.Delegation.Messages.Holes.Work.Steps;

/// <summary>The tool that failed, and why.</summary>
public sealed record AgentWorkFailedHoles(string Tool, string Text);
