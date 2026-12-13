namespace LouisAgent.DocDiagrams.Messages.Holes;

/// <summary>The JSON written from a doc's lines, the doc, and the link that takes the lines' place.</summary>
public sealed record ImportedHoles(string Path, int Start, int End, string Doc, string Link);
