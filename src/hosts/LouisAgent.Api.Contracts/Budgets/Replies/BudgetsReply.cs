namespace LouisAgent.Api.Contracts.Budgets.Replies;

/// <summary>Every budget the host keeps, and what has been spent so far, so the page reads one answer.</summary>
/// <param name="Budgets">The budgets, in the order the store lists them.</param>
/// <param name="Use">What has been spent today and this month.</param>
public sealed record BudgetsReply(IReadOnlyList<Budget> Budgets, BudgetUseReply Use);
