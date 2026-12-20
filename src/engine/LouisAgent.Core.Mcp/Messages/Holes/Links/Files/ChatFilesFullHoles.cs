namespace LouisAgent.Core.Mcp.Messages.Holes.Links.Files;

/// <summary>What a chat's files would have come to with one more, and the most a chat may keep.</summary>
public sealed record ChatFilesFullHoles(string Total, string Limit);
