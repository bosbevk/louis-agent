namespace LouisAgent.DocDiagrams.Messages.Holes;

/// <summary>How a run went: what was written, unchanged, stale and unreadable.</summary>
public sealed record SummaryHoles(int Written, int Unchanged, int Stale, int Failed);
