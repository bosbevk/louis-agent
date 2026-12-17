namespace LouisAgent.Core.Mcp.Messages.Holes.Listing.Reasons;

/// <summary>The server whose tools changed, the key that was set for others, and the hash to copy there.</summary>
public sealed record HashNotMatchedHoles(string Server, string Key, string Hash);
