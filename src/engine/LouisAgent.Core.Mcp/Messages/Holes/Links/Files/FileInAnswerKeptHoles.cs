namespace LouisAgent.Core.Mcp.Messages.Holes.Links.Files;

/// <summary>
/// A picture or a file an answer held that the chat now keeps: the name a tool finds it by, its kind and its size.
/// </summary>
public sealed record FileInAnswerKeptHoles(string File, string Kind, string Size);
