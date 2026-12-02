using LouisAgent.Core.Usage.Messages.Holes;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Core.Usage.Messages;

/// <summary>Log lines for the usage ledger, written to the console and the run file.</summary>
public enum UsageLogMessage
{
    [Description("Could not write {File}: {Reason}")]
    [Holes(typeof(LedgerWriteFailedHoles))]
    LedgerWriteFailed,

    [Description(
        "Line {Number} of {Path} is not a usage record, so the budgets' running total leaves it out: {Reason}")]
    [Holes(typeof(LedgerLineSkippedHoles))]
    LedgerLineSkipped,

    [Description("{Model} has no price in the price table, so its requests add nothing to the budgets' running totals")]
    [Holes(typeof(RequestNotPricedHoles))]
    RequestNotPriced,
}
