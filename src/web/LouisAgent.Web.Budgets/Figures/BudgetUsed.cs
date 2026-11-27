using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Replies;

namespace LouisAgent.Web.Budgets.Figures;

/// <summary>
/// How much of a budget is used, beside it on the page: what was spent against it and the share of its limit, when one
/// number says so. A budget for each chat, task or run has no one number, since each has its own.
/// </summary>
/// <remarks>
/// Ask the type (ADR 0123): which of the spending figures a budget is read against is known here, once, so the page
/// only draws it.
/// </remarks>
/// <param name="Spent">What was spent against it, in US dollars; null when unknown or when each has its own.</param>
/// <param name="Percent">The share of its limit, rounded down; null when the spending isn't one number.</param>
/// <param name="Each">Whether the budget is for each chat, task or run, which has no one number.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public sealed record BudgetUsed(decimal? Spent, int? Percent, bool Each)
{
    /// <summary>How much of this budget the spending uses.</summary>
    public static BudgetUsed Of(Budget budget, BudgetUseReply use)
    {
        if (budget.Scope is BudgetScope.Session or BudgetScope.Task or BudgetScope.Run) return new(null, null, true);
        decimal? spent = SpentAgainst(budget, use);
        return new BudgetUsed(spent, spent is { } amount ? (int)Math.Floor(amount / budget.LimitUsd * 100) : null,
            false);
    }

    /// <summary>The figure a day's or a month's budget is read against: who it is for, in its period.</summary>
    /// <remarks>A switch expression on the shape, one arm a case (ADR 0051).</remarks>
    private static decimal? SpentAgainst(Budget budget, BudgetUseReply use) => (budget.For, budget.Scope) switch
    {
        (BudgetFor.EachVisitor, _) => use.MostByOneVisitorToday,
        (BudgetFor.Visitors, BudgetScope.Day) => use.Today.Visitors,
        (BudgetFor.Visitors, _) => use.Month.Visitors,
        (_, BudgetScope.Day) => use.Today.Everyone,
        _ => use.Month.Everyone
    };
}
