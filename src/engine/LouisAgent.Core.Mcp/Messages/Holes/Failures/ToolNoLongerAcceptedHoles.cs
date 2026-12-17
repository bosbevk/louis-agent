namespace LouisAgent.Core.Mcp.Messages.Holes.Failures;

/// <summary>The tool that wasn't called since its server's tools changed, by the name the agent calls it.</summary>
public sealed record ToolNoLongerAcceptedHoles(string Tool);
