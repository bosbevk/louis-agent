namespace LouisAgent.Core.Mcp.Messages.Holes.Listing.Reasons;

/// <summary>The key a person still has to set, the server it is for, and the hash to copy there.</summary>
public sealed record HashNotSetHoles(string Key, string Server, string Hash);
