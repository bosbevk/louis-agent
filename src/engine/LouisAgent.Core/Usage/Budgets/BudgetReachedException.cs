using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Usage.Messages;
using LouisAgent.Core.Usage.Messages.Holes;

namespace LouisAgent.Core.Usage.Budgets;

/// <summary>
/// Ends a turn before a request the budgets refused, carrying the budget reached, so a host can say so in its own
/// words and an eval run can stop.
/// </summary>
/// <param name="reached">The budget at its limit.</param>
public sealed class BudgetReachedException(BudgetReached reached)
    : Exception(MessageText.Format(UsageErrorMessage.BudgetReached, BudgetReachedHoles.Of(reached)))
{
    /// <summary>The budget at its limit.</summary>
    public BudgetReached Reached => reached;
}
