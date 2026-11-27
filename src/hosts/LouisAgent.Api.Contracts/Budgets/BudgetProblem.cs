namespace LouisAgent.Api.Contracts.Budgets;

/// <summary>
/// Something wrong with a budget, named but not worded: the API words it for its answer and the page for the person,
/// each in its own texts, so the contracts hold no text.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum BudgetProblem
{
    /// <summary>The limit is 0 or less, so nothing could ever be spent under it.</summary>
    LimitNotPositive,

    /// <summary>A warning is at 0 or below, or at the whole limit or above, where it would say nothing new.</summary>
    WarnOutOfRange,

    /// <summary>
    /// A budget for each visitor covers more than a day, but a visitor is only known by the day's hash.
    /// </summary>
    EachVisitorBeyondADay
}
