namespace LouisAgent.AuditCheck.Messages.Holes.Chain;

/// <summary>Where the record's end is torn: the file, the line in it, where its bytes start and how many.</summary>
public sealed record TornHoles(string File, int Line, long Offset, int Length);
