namespace LouisAgent.Api.Contracts.Budgets.Replies;

/// <summary>What was spent in a day or a month, in US dollars, by everyone and by the visitors.</summary>
/// <param name="Everyone">Every priced request in the period; null when none was priced.</param>
/// <param name="Visitors">The priced requests of the sessions the open door let in; null when none was priced.</param>
public sealed record BudgetPeriodUse(decimal? Everyone, decimal? Visitors);
