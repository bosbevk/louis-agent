namespace LouisAgent.Core.Mcp.Messages.Holes.Connecting.Checks;

/// <summary>The holes of a request a server was given no token for: the server's name, and why.</summary>
public sealed record TokenNotGivenHoles(string Server, string Reason);
