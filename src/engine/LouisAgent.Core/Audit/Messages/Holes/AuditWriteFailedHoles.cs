namespace LouisAgent.Core.Audit.Messages.Holes;

/// <summary>The audit store a write failed in, and why.</summary>
public sealed record AuditWriteFailedHoles(string Where, string Reason);
