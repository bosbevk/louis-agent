namespace LouisAgent.Core.Usage.Budgets;

/// <summary>A budget passed one of its warnings: how far along it is, and whether the visitor is told.</summary>
/// <param name="BudgetId">The budget's name, such as <c>visitor-day</c>.</param>
/// <param name="Fraction">The warning passed, a fraction of the limit, such as 0.8.</param>
/// <param name="SpentUsd">
/// What is known to be spent toward it, in US dollars: less than the warning where stopped answers passed it.
/// </param>
/// <param name="LimitUsd">Its limit, in US dollars.</param>
/// <param name="ToTheVisitor">
/// Whether it is the visitor's own, a chat's or a visitor's day, which their chat shows.
/// </param>
/// <param name="OpensAt">
/// When a day's or a month's budget starts again, in UTC; none for a chat, a run or a task.
/// </param>
public sealed record BudgetWarning(
    string BudgetId,
    decimal Fraction,
    decimal SpentUsd,
    decimal LimitUsd,
    bool ToTheVisitor,
    DateTimeOffset? OpensAt = null);
