namespace LouisAgent.Core.Mcp.Messages.Holes.Listing.Logged;

/// <summary>The server that gave no list, and the failure in .NET's or the server's own words, on one line.</summary>
public sealed record ServerSilentWhyHoles(string Server, string Why);
