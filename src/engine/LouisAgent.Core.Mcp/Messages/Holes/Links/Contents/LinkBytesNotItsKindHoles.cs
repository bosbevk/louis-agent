namespace LouisAgent.Core.Mcp.Messages.Holes.Links.Contents;

/// <summary>The handle of a link whose bytes aren't the kind its server named, the server, and that kind.</summary>
public sealed record LinkBytesNotItsKindHoles(string Handle, string Server, string Kind);
