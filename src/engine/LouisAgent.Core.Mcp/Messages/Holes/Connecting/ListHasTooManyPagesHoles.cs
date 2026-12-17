namespace LouisAgent.Core.Mcp.Messages.Holes.Connecting;

/// <summary>The server whose list didn't end, and the most pages one may have.</summary>
public sealed record ListHasTooManyPagesHoles(string Server, int Pages);
