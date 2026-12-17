namespace LouisAgent.Core.Mcp.Messages.Holes.Words;

/// <summary>The start of a server's words, and how many characters of them were left out.</summary>
public sealed record WordsCutHoles(string Start, int More);
