using System.Globalization;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Choices;

namespace LouisAgent.Web.Budgets.Drafts;

/// <summary>
/// A budget as the form holds it while an admin types: who it is for, what it covers, the limit, the warnings as
/// percents ("50, 80") and the action. Its id is who and what together, so one budget is kept for each pair.
/// </summary>
/// <remarks>
/// A class, since the form changes it as the admin types (ADR 0040); the budget it makes is the record the API takes.
/// </remarks>
public sealed class BudgetDraft
{
    /// <summary>What a percent is of the whole.</summary>
    private const decimal Whole = 100m;

    /// <summary>Who the budget is for.</summary>
    public BudgetFor For { get; set; } = BudgetFor.Everyone;

    /// <summary>What its limit covers.</summary>
    public BudgetScope Scope { get; set; } = BudgetScope.Month;

    /// <summary>The limit, in US dollars, as typed; none until typed.</summary>
    public decimal? LimitUsd { get; set; }

    /// <summary>The percents it warns at, as typed, such as "50, 80".</summary>
    public string WarnAt { get; set; } = "";

    /// <summary>What it does at the limit.</summary>
    public BudgetAction Action { get; set; } = BudgetAction.Stop;

    /// <summary>A draft of a kept budget, to change it.</summary>
    public static BudgetDraft Of(Budget budget) => new()
    {
        For = budget.For,
        Scope = budget.Scope,
        LimitUsd = budget.LimitUsd,
        WarnAt = string.Join(", ", budget.WarnAt.Select(fraction =>
            (fraction * Whole).ToString("0.##", CultureInfo.InvariantCulture))),
        Action = budget.Action
    };

    /// <summary>The id a budget for this pair is kept under, such as <c>each-visitor-day</c>.</summary>
    public string Id => $"{For.Wire()}-{Scope.Wire()}";

    /// <summary>The budget the draft makes; none while the limit or a warning isn't a number.</summary>
    public Budget? ToBudget()
    {
        if (LimitUsd is not { } limit) return null;
        var fractions = new List<decimal>();
        var typedPercents = WarnAt.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        foreach (string typed in typedPercents)
        {
            if (!decimal.TryParse(typed, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal percent))
                return null;
            fractions.Add(percent / Whole);
        }

        return new Budget(Id, For, Scope, limit, fractions, Action);
    }
}
