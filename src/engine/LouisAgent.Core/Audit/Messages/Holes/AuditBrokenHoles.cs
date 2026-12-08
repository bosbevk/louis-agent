namespace LouisAgent.Core.Audit.Messages.Holes;

/// <summary>The audit store that stopped taking calls, and the failure that stopped it.</summary>
public sealed record AuditBrokenHoles(string Where, string Reason);
