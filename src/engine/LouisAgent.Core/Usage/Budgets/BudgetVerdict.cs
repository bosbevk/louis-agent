namespace LouisAgent.Core.Usage.Budgets;

/// <summary>
/// What the budgets say before a request: go, go with the warnings passed on the way, or stop at the budget reached.
/// </summary>
/// <param name="Stop">The budget whose limit is reached; none lets the request go.</param>
/// <param name="Warnings">The thresholds passed since the last request, each said once.</param>
public sealed record BudgetVerdict(BudgetReached? Stop, IReadOnlyList<BudgetWarning> Warnings)
{
    /// <summary>Nothing to say: the request goes.</summary>
    public static readonly BudgetVerdict Go = new(null, []);
}
