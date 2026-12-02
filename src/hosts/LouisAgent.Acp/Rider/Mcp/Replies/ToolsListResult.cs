namespace LouisAgent.Acp.Rider.Mcp.Replies;

/// <summary>The tools Rider lists.</summary>
public sealed record ToolsListResult(IReadOnlyList<ListedTool>? Tools);
