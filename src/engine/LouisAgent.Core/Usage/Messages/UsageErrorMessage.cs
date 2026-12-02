using LouisAgent.Core.Usage.Messages.Holes;
using System.ComponentModel;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Core.Usage.Messages;

/// <summary>Exception texts for the usage ledger area: what is wrong and how to fix it.</summary>
public enum UsageErrorMessage
{
    [Description("{Path} line {Number} is not a usage record: {Reason}")]
    [Holes(typeof(NotAUsageRecordHoles))]
    NotAUsageRecord,

    [Description("Budget {BudgetId} has reached its limit: ${Spent} of ${Limit} spent, so no request was sent")]
    [Holes(typeof(BudgetReachedHoles))]
    BudgetReached,
}
