namespace LouisAgent.Core.Mcp.Messages.Holes.Connecting;

/// <summary>The server whose reply was too large, and the most bytes one may hold.</summary>
public sealed record ReplyTooLargeHoles(string Server, long Limit);
