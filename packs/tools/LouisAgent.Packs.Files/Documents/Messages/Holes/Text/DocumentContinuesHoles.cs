namespace LouisAgent.Packs.Files.Documents.Messages.Holes.Text;

/// <summary>The part of a long document shown, and its whole length, so the model knows where to read on.</summary>
public sealed record DocumentContinuesHoles(int Start, int End, int Length);
