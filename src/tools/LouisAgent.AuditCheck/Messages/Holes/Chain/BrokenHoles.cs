namespace LouisAgent.AuditCheck.Messages.Holes.Chain;

/// <summary>Where the chain breaks: the file, the line in it, the sequence due there and what is wrong.</summary>
public sealed record BrokenHoles(string File, int Line, long Sequence, string Problem);
