namespace LouisAgent.Core.Usage.Messages.Holes;

/// <summary>The ledger's file a record couldn't be written to, and why.</summary>
public sealed record LedgerWriteFailedHoles(string File, string Reason);
