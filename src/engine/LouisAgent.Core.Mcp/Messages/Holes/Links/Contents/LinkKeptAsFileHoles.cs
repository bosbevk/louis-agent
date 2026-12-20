namespace LouisAgent.Core.Mcp.Messages.Holes.Links.Contents;

/// <summary>
/// A linked file the chat now keeps: the handle it came by, the name a tool finds it by, its kind and its size.
/// </summary>
public sealed record LinkKeptAsFileHoles(string Handle, string File, string Kind, string Size);
