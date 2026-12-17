namespace LouisAgent.Core.Mcp.Messages.Holes.Connecting;

/// <summary>The server that wanted a call sent again before it would finish it.</summary>
public sealed record AskedForAnotherRoundHoles(string Server);
