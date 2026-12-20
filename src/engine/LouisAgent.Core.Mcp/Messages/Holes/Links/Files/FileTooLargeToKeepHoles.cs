namespace LouisAgent.Core.Mcp.Messages.Holes.Links.Files;

/// <summary>How big a file the chat refused is, and the most one file may be.</summary>
public sealed record FileTooLargeToKeepHoles(string Size, string Limit);
