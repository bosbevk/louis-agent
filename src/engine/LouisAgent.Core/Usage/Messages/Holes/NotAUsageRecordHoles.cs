namespace LouisAgent.Core.Usage.Messages.Holes;

/// <summary>A line of a ledger that isn't a usage record: the file, the line's number, and what the reader said.</summary>
public sealed record NotAUsageRecordHoles(string Path, int Number, string Reason);
