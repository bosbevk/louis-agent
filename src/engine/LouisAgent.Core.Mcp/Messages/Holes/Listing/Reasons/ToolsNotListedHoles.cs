namespace LouisAgent.Core.Mcp.Messages.Holes.Listing.Reasons;

/// <summary>The key that names the tools, those of them the server doesn't list, and the server.</summary>
public sealed record ToolsNotListedHoles(string Key, string Tools, string Server);
