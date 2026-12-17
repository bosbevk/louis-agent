namespace LouisAgent.Core.Mcp.Messages.Holes.Calls;

/// <summary>
/// The tool that answered that it failed, by the name the agent calls it, and what it said of it, framed.
/// </summary>
public sealed record ToolFailedHoles(string Tool, string Said);
