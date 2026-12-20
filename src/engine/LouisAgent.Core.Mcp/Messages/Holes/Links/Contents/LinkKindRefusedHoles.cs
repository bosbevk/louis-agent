namespace LouisAgent.Core.Mcp.Messages.Holes.Links.Contents;

/// <summary>The handle of a link whose kind isn't kept, the kind the server named, and the kinds that are.</summary>
public sealed record LinkKindRefusedHoles(string Handle, string Kind, string Kinds);
