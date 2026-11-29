namespace LouisAgent.Evals.Runs.Stops;

/// <summary>
/// The agent's turn ended at one of the site's budgets (F7.2): every ask after it would be stopped the same way, so it
/// stops the run, as an account limit does.
/// </summary>
/// <param name="reason">What the API said, when the budget opens again among it when it does.</param>
public sealed class AgentBudgetReachedException(string reason) : Exception(reason);
