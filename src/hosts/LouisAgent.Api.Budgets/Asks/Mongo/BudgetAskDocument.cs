using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Budgets.Messages;
using LouisAgent.Api.Budgets.Messages.Holes;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Choices;
using MongoDB.Bson.Serialization.Attributes;

namespace LouisAgent.Api.Budgets.Asks.Mongo;

/// <summary>
/// An ask as the <c>budget_asks</c> collection keeps it (F7.3): under one id for its chat and budget together, its
/// answer by its wire name, and when it was asked as a UTC date.
/// </summary>
/// <param name="Id">The chat and the budget together, so one ask per pair.</param>
/// <param name="Session">The chat that asked.</param>
/// <param name="BudgetId">The budget it reached.</param>
/// <param name="Answer">Where the ask stands, by its wire name.</param>
/// <param name="Grants">How many more of the budget's limit the chat was given.</param>
/// <param name="AskedAt">When the chat last asked, in UTC.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0048-mongo-through-records.md">ADR 0048: MongoDB goes through records</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0046-dates-are-utc.md">ADR 0046: dates are UTC</seealso>
internal sealed record BudgetAskDocument(
    [property: BsonId] string Id,
    [property: BsonElement("session")] string Session,
    [property: BsonElement("budget_id")] string BudgetId,
    [property: BsonElement("answer")] string Answer,
    [property: BsonElement("grants")] int Grants,
    [property: BsonElement("asked_at")] DateTime AskedAt)
{
    /// <summary>
    /// The one id of a chat's ask on a budget; a budget's id is one segment of an address, so it holds no '/'.
    /// </summary>
    public static string IdOf(string session, string budgetId) => $"{session}/{budgetId}";

    /// <summary>The document for an ask.</summary>
    public static BudgetAskDocument Of(BudgetAsk ask) =>
        new(IdOf(ask.Session, ask.BudgetId), ask.Session, ask.BudgetId, ask.Answer.Wire(), ask.Grants,
            ask.AskedAt.UtcDateTime);

    /// <summary>
    /// The ask as the store hands it back. An answer the store doesn't know means the document was written by
    /// something else, so it fails loud rather than becoming another ask than the one kept.
    /// </summary>
    public BudgetAsk ToAsk()
    {
        if (!SettingChoice.TryParse(Answer, out BudgetAskAnswer? answer) || answer is not { } known)
        {
            var unknown = new UnknownStoredAnswerHoles(Id, Answer);
            throw new InvalidOperationException(MessageText.Format(BudgetMessage.UnknownStoredAnswer, unknown));
        }

        var askedAt = new DateTimeOffset(DateTime.SpecifyKind(AskedAt, DateTimeKind.Utc));
        return new BudgetAsk(Session, BudgetId, known, Grants, askedAt);
    }
}
