namespace LouisAgent.Core.Mcp.Messages.Holes.Links.Contents;

/// <summary>The server that answered a read with nothing, and the handle read.</summary>
public sealed record LinkHeldNothingHoles(string Server, string Handle);
