namespace LouisAgent.AuditCheck.Messages.Holes.Chain;

/// <summary>The first sequence still kept, when older months have been retired.</summary>
public sealed record RetainedHoles(long From);
