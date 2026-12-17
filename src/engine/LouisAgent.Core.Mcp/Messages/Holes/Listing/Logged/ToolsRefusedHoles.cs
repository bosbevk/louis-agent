namespace LouisAgent.Core.Mcp.Messages.Holes.Listing.Logged;

/// <summary>Why a list was refused, as a person reads it everywhere, and the version the server gives itself.</summary>
public sealed record ToolsRefusedHoles(string Reason, string Version);
