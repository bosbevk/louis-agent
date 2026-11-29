namespace LouisAgent.Core.Hosting.Messages.Holes.Ledger;

/// <summary>Where the host writes its usage ledger, one file a month.</summary>
public sealed record LedgerAtHoles(string Path);
