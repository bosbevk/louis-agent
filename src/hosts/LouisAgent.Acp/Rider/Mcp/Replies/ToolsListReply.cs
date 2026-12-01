namespace LouisAgent.Acp.Rider.Mcp.Replies;

/// <summary>Rider's answer to <c>tools/list</c>; no result when it answered with an error.</summary>
public sealed record ToolsListReply(ToolsListResult? Result);
