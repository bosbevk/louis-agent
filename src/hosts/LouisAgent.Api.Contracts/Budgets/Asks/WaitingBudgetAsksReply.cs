namespace LouisAgent.Api.Contracts.Budgets.Asks;

/// <summary>The asks waiting for the site's owner (F7.3), oldest first, for the admin's budgets page.</summary>
/// <param name="Asks">Each waiting ask, with what its chat spent.</param>
public sealed record WaitingBudgetAsksReply(IReadOnlyList<WaitingBudgetAsk> Asks);
