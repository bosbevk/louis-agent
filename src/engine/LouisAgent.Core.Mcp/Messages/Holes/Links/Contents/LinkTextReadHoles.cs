namespace LouisAgent.Core.Mcp.Messages.Holes.Links.Contents;

/// <summary>A text a server gave for a link: the handle, the kind the server named, and the text itself.</summary>
public sealed record LinkTextReadHoles(string Handle, string Kind, string Text);
