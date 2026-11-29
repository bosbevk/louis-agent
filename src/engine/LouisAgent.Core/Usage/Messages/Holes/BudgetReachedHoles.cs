using System.Globalization;
using LouisAgent.Core.Usage.Budgets;

namespace LouisAgent.Core.Usage.Messages.Holes;

/// <summary>The budget at its limit, with what was spent and the limit, in US dollars to the cent.</summary>
public sealed record BudgetReachedHoles(string BudgetId, string Spent, string Limit)
{
    /// <summary>The budget reached, its amounts written the same way on every machine.</summary>
    public static BudgetReachedHoles Of(BudgetReached reached) => new(reached.BudgetId,
        reached.SpentUsd.ToString("0.00", CultureInfo.InvariantCulture),
        reached.LimitUsd.ToString("0.00", CultureInfo.InvariantCulture));
}
