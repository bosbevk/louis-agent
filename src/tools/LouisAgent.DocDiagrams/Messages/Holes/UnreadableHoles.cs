namespace LouisAgent.DocDiagrams.Messages.Holes;

/// <summary>The file that can't be drawn, and why.</summary>
public sealed record UnreadableHoles(string Path, string Reason);
