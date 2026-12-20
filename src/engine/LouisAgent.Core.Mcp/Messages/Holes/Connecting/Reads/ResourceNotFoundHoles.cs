namespace LouisAgent.Core.Mcp.Messages.Holes.Connecting.Reads;

/// <summary>The server that had nothing at the address it was asked to read.</summary>
public sealed record ResourceNotFoundHoles(string Server);
