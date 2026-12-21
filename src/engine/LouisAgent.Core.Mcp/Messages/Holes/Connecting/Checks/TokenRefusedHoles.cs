namespace LouisAgent.Core.Mcp.Messages.Holes.Connecting.Checks;

/// <summary>
/// The holes of a token a server refused: the server's name, the status it answered, and its error code.
/// </summary>
public sealed record TokenRefusedHoles(string Server, int Status, string Error);
