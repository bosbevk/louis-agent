namespace LouisAgent.Api.Contracts.Budgets.Replies;

/// <summary>
/// What one budget did today (F7.2): how many warnings it gave, and how many requests it stopped. A budget that did
/// neither today isn't listed.
/// </summary>
/// <param name="BudgetId">The budget's name in its address.</param>
/// <param name="Warnings">The warnings it gave today, each threshold of each total once.</param>
/// <param name="Stops">The requests it stopped today, each one sent nothing.</param>
public sealed record BudgetToday(string BudgetId, int Warnings, int Stops);
