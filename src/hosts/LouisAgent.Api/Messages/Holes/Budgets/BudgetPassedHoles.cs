namespace LouisAgent.Api.Messages.Holes.Budgets;

/// <summary>
/// A budget that passed a warning: which, how far, its limit, the session, and what was spent, in US dollars.
/// </summary>
public sealed record BudgetPassedHoles(string BudgetId, string Percent, string Limit, string Session, string Spent);
