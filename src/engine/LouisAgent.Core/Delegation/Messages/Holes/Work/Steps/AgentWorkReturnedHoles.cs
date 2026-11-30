namespace LouisAgent.Core.Delegation.Messages.Holes.Work.Steps;

/// <summary>The tool that answered, and what came back.</summary>
public sealed record AgentWorkReturnedHoles(string Tool, string Text);
