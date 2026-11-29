namespace LouisAgent.Api.Contracts.Budgets.Asks;

/// <summary>
/// A chat's ask waiting for the site's owner (F7.3), as the admin's list shows it: whose chat, which budget, the
/// grants it had, when it asked, and what the chat has spent at that budget.
/// </summary>
/// <param name="Session">The chat that asks.</param>
/// <param name="BudgetId">The ask budget it stopped at.</param>
/// <param name="Grants">How many more limits the owner already gave this chat at that budget.</param>
/// <param name="AskedAt">When it asked, in UTC.</param>
/// <param name="SpentUsd">What the chat spent at that budget, in US dollars; none when the budget is gone.</param>
public sealed record WaitingBudgetAsk(
    string Session,
    string BudgetId,
    int Grants,
    DateTimeOffset AskedAt,
    decimal? SpentUsd);
