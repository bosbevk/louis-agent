namespace LouisAgent.Acp.Messages.Holes.Log.Rider.Mcp;

/// <summary>The Rider address that couldn't be reached, and why.</summary>
public sealed record McpConnectFailedHoles(string Endpoint, string Reason);
