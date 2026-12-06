namespace LouisAgent.Core.Agent.Messages.Holes;

/// <summary>The tool the model called while its answer owed another, and the tool it owes.</summary>
public sealed record OnlyOwedToolHoles(string Called, string Tool);
