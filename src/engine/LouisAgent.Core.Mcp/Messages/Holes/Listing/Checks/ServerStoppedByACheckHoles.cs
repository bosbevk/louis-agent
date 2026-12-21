namespace LouisAgent.Core.Mcp.Messages.Holes.Listing.Checks;

/// <summary>
/// The holes of a server a check stopped: its name, and the check's own words, which hold no address and no token.
/// </summary>
public sealed record ServerStoppedByACheckHoles(string Server, string Ending);
