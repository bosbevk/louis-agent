namespace LouisAgent.Core.Mcp.Messages.Holes.Listing.Reasons;

/// <summary>The key that names the tools, those of them the server lists more than once, and the server.</summary>
public sealed record ToolsListedTwiceHoles(string Key, string Tools, string Server);
