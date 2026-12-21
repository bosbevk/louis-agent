namespace LouisAgent.Core.Mcp.Messages.Holes.Connecting.Checks;

/// <summary>The holes of a token a server refused without an error code: the server's name, and the status.</summary>
public sealed record TokenRefusedWithoutErrorCodeHoles(string Server, int Status);
