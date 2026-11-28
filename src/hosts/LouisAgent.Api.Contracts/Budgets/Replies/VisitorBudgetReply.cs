namespace LouisAgent.Api.Contracts.Budgets.Replies;

/// <summary>
/// What a visitor sees of their own day (F7.1): the limit a day's budget for each visitor sets them, and what they
/// spent today, both in US dollars, which a page shows in the currency the viewer picks.
/// </summary>
/// <param name="LimitUsd">
/// Their day's limit, the tightest budget for each visitor; none when no such budget is set.
/// </param>
/// <param name="SpentUsd">
/// What they spent today; 0 when they asked nothing, unknown when nothing of it was priced.
/// </param>
public sealed record VisitorBudgetReply(decimal? LimitUsd, decimal? SpentUsd);
