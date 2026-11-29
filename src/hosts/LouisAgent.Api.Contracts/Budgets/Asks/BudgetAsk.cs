namespace LouisAgent.Api.Contracts.Budgets.Asks;

/// <summary>
/// A chat's ask to go on past one ask budget (F7.3): where it stands, how many times it was granted one more of the
/// budget's limit, and when it was last asked. One per chat and budget.
/// </summary>
/// <param name="Session">The chat that asked.</param>
/// <param name="BudgetId">The budget it reached.</param>
/// <param name="Answer">Where the ask stands.</param>
/// <param name="Grants">
/// How many more of the budget's limit the chat was given: its limit is the budget's times one plus these.
/// </param>
/// <param name="AskedAt">When the chat last asked, in UTC.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed record BudgetAsk(
    string Session,
    string BudgetId,
    BudgetAskAnswer Answer,
    int Grants,
    DateTimeOffset AskedAt);
