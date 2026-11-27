namespace LouisAgent.Api.Contracts.Budgets.Replies;

/// <summary>
/// What has been spent so far, for the budgets page to show beside the limits: today, this month, and the most any
/// one visitor spent today. A request nobody could price is counted apart, never as free (ADR 0007).
/// </summary>
/// <param name="Today">The UTC day so far.</param>
/// <param name="Month">The UTC month so far.</param>
/// <param name="MostByOneVisitorToday">
/// The most one visitor spent today, in US dollars; null when none was priced.
/// </param>
/// <param name="Unpriced">How many requests this month had no price.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0007-measure-every-request.md">ADR 0007: measure every request</seealso>
public sealed record BudgetUseReply(
    BudgetPeriodUse Today,
    BudgetPeriodUse Month,
    decimal? MostByOneVisitorToday,
    int Unpriced);
