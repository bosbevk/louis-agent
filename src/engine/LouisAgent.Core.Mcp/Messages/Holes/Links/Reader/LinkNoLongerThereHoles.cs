namespace LouisAgent.Core.Mcp.Messages.Holes.Links.Reader;

/// <summary>The reader whose link its server no longer has, and the server.</summary>
public sealed record LinkNoLongerThereHoles(string Tool, string Server);
