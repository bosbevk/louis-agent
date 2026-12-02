namespace LouisAgent.Acp.Rider.Mcp.Requests;

/// <summary>How this client names itself to Rider.</summary>
public sealed record McpClientName(string Name, string Version);
