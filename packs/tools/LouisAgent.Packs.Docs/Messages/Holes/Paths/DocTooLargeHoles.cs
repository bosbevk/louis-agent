namespace LouisAgent.Packs.Docs.Messages.Holes.Paths;

/// <summary>The doc too big to be read whole, and the most a doc read whole may be.</summary>
public sealed record DocTooLargeHoles(string Path, string Max);
