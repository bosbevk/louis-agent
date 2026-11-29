namespace LouisAgent.Evals.Messages.Holes.Stops;

/// <summary>
/// What a run stopped by one of the site's budgets says (F7.2): whose request it stopped, the agent's or the judge's,
/// and what was said.
/// </summary>
public sealed record BudgetReachedHoles(string Whose, string Reason);
