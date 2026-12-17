namespace LouisAgent.Core.Mcp.Messages.Holes.Listing.Reasons;

/// <summary>The server that went silent, and when its last list came, written for a person in UTC.</summary>
public sealed record ServerSilentSinceHoles(string Server, string Since);
