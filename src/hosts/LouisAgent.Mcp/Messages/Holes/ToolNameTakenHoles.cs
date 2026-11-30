namespace LouisAgent.Mcp.Messages.Holes;

/// <summary>The name of a tool the server already publishes, so another of the same name is skipped.</summary>
public sealed record ToolNameTakenHoles(string Name);
