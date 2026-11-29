namespace LouisAgent.Api.Contracts.Budgets.Asks;

/// <summary>Where a chat stands at its ask budgets (F7.3), for the chat that checks while it waits.</summary>
/// <param name="State">Nothing to ask, waiting, refused, or free to go on.</param>
public sealed record BudgetAskReply(BudgetAskState State);
