namespace LouisAgent.Core.Usage.Budgets;

/// <summary>A budget at its limit, so no further request is sent: what was spent, and when it opens again.</summary>
/// <param name="BudgetId">The budget's name, such as <c>chat-cap</c>.</param>
/// <param name="SpentUsd">
/// What is known to be spent toward it, in US dollars: less than the limit where stopped answers brought it there.
/// </param>
/// <param name="LimitUsd">Its limit, in US dollars.</param>
/// <param name="OpensAt">
/// When a day's or a month's budget starts again, in UTC; none for a chat, a run or a task.
/// </param>
/// <param name="Asks">Whether the budget asks to go on at its limit, rather than only stopping.</param>
public sealed record BudgetReached(
    string BudgetId,
    decimal SpentUsd,
    decimal LimitUsd,
    DateTimeOffset? OpensAt,
    bool Asks = false);
