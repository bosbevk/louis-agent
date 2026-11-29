using System.Globalization;
using LouisAgent.Core.Usage.Budgets;

namespace LouisAgent.Core.Usage.Messages.Holes;

/// <summary>
/// The budget at its limit, with what was spent and the limit, in US dollars at least to the cent and down to the
/// ledger's six decimals, so a small budget doesn't read $0.00.
/// </summary>
public sealed record BudgetReachedHoles(string BudgetId, string Spent, string Limit)
{
    /// <summary>How an amount is written, the same on every machine.</summary>
    private const string DollarsFormat = "0.00####";

    /// <summary>The budget reached, its amounts written the same way on every machine.</summary>
    public static BudgetReachedHoles Of(BudgetReached reached) => new(reached.BudgetId,
        reached.SpentUsd.ToString(DollarsFormat, CultureInfo.InvariantCulture),
        reached.LimitUsd.ToString(DollarsFormat, CultureInfo.InvariantCulture));
}
