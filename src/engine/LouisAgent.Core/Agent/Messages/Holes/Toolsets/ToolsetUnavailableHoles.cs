namespace LouisAgent.Core.Agent.Messages.Holes.Toolsets;

/// <summary>A toolset that can't be loaded now, and what it says about itself.</summary>
public sealed record ToolsetUnavailableHoles(string Name, string Reason);
