namespace LouisAgent.Core.Mcp.Messages.Holes.Links;

/// <summary>
/// What a reading server says of a thing it links to, each on one line, with the handle we gave it and the tool that
/// reads it.
/// </summary>
public sealed record LinkGivenToReadHoles(string Name, string Kind, string Size, string Handle, string Reader);
