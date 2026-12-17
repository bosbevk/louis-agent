namespace LouisAgent.Core.Mcp.Messages.Holes.Calls;

/// <summary>What a server says of a thing it links to, each on one line.</summary>
public sealed record LinkGivenHoles(string Name, string Kind, string Size);
