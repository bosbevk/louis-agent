namespace LouisAgent.Core.Usage.Messages.Holes;

/// <summary>A line of the ledger left out of the running total, where it is, and why it isn't a record.</summary>
public sealed record LedgerLineSkippedHoles(string Path, int Number, string Reason)
{
    /// <summary>The line the reader couldn't read, as it named it.</summary>
    public static LedgerLineSkippedHoles Of(NotAUsageRecordHoles line) => new(line.Path, line.Number, line.Reason);
}
