namespace LouisAgent.Api.Contracts.Budgets.Replies;

/// <summary>
/// Every budget the host keeps, what has been spent so far, and what each budget did today, so the page reads one
/// answer.
/// </summary>
/// <param name="Budgets">The budgets, in the order the store lists them.</param>
/// <param name="Use">What has been spent today and this month.</param>
/// <param name="Today">What each budget that warned or stopped today did (F7.2); the quiet ones aren't listed.</param>
public sealed record BudgetsReply(IReadOnlyList<Budget> Budgets, BudgetUseReply Use, IReadOnlyList<BudgetToday> Today);
