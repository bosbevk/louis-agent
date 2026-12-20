namespace LouisAgent.Core.Mcp.Messages.Holes.Links.Reader;

/// <summary>The reader that read nothing, its server, and how long and how many links a chat keeps.</summary>
public sealed record LinkNotInThisChatHoles(string Tool, string Server, string LastFor, string Kept);
