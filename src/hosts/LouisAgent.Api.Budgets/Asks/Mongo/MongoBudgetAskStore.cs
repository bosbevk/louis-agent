using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Choices;
using MongoDB.Driver;

namespace LouisAgent.Api.Budgets.Asks.Mongo;

/// <summary>
/// Keeps the chats' asks in MongoDB, in a <c>budget_asks</c> collection of the database the host keeps its chats and
/// budgets in (F7.3), so a restart loses no ask and no grant.
/// </summary>
/// <remarks>
/// One of the strategies behind <see cref="IBudgetAskStore" />, on a typed collection (ADR 0048), as
/// <c>MongoBudgetStore</c> is. The id joins the chat and the budget, so a save is a replace with upsert and there is
/// one ask per pair, as in memory; the waiting list sorts by when it was asked in the query.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0048-mongo-through-records.md">ADR 0048: MongoDB goes through records</seealso>
internal sealed class MongoBudgetAskStore(IMongoDatabase database) : IBudgetAskStore
{
    private readonly IMongoCollection<BudgetAskDocument> _asks =
        database.GetCollection<BudgetAskDocument>("budget_asks");

    /// <inheritdoc/>
    public async Task<BudgetAsk?> FindAsync(string session, string budgetId,
        CancellationToken cancellationToken = default)
    {
        string id = BudgetAskDocument.IdOf(session, budgetId);
        var document = await _asks.Find(stored => stored.Id == id).FirstOrDefaultAsync(cancellationToken);
        return document?.ToAsk();
    }

    /// <inheritdoc/>
    public async Task SaveAsync(BudgetAsk ask, CancellationToken cancellationToken = default)
    {
        var document = BudgetAskDocument.Of(ask);
        await _asks.ReplaceOneAsync(stored => stored.Id == document.Id, document,
            new ReplaceOptions { IsUpsert = true }, cancellationToken);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// One FindOneAndUpdate whose filter says the ask still waits: MongoDB finds and changes the one document as one
    /// step, so of two answers at once only one matches (FX273).
    /// </remarks>
    public async Task<BudgetAsk?> TryAnswerAsync(string session, string budgetId, BudgetAskAnswer answer,
        CancellationToken cancellationToken = default)
    {
        string id = BudgetAskDocument.IdOf(session, budgetId);
        string waiting = BudgetAskAnswer.Waiting.Wire();
        int grant = answer == BudgetAskAnswer.Approved ? 1 : 0;
        var change = Builders<BudgetAskDocument>.Update.Set(stored => stored.Answer, answer.Wire())
            .Inc(stored => stored.Grants, grant);
        var after = new FindOneAndUpdateOptions<BudgetAskDocument> { ReturnDocument = ReturnDocument.After };
        var answered = await _asks.FindOneAndUpdateAsync<BudgetAskDocument>(
            stored => stored.Id == id && stored.Answer == waiting, change, after, cancellationToken);
        return answered?.ToAsk();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// One update whose filter names the grants seen, and adds one: a second at once matches nothing. With none seen
    /// it may add the ask, and a second insert of the same id is refused by its key, which reads as not given.
    /// </remarks>
    public async Task<bool> TryGrantAsync(string session, string budgetId, int grantsSeen, DateTimeOffset at,
        CancellationToken cancellationToken = default)
    {
        string id = BudgetAskDocument.IdOf(session, budgetId);
        var change = Builders<BudgetAskDocument>.Update
            .Set(stored => stored.Answer, BudgetAskAnswer.Approved.Wire())
            .Set(stored => stored.AskedAt, at.UtcDateTime)
            .Inc(stored => stored.Grants, 1)
            .SetOnInsert(stored => stored.Session, session)
            .SetOnInsert(stored => stored.BudgetId, budgetId);
        var options = new UpdateOptions { IsUpsert = grantsSeen == 0 };
        try
        {
            var result = await _asks.UpdateOneAsync(stored => stored.Id == id && stored.Grants == grantsSeen, change,
                options, cancellationToken);
            return result.ModifiedCount + (result.UpsertedId is null ? 0 : 1) == 1;
        }
        catch (MongoWriteException write) when (write.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // Another grant added the ask first.
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<BudgetAsk>> WaitingAsync(CancellationToken cancellationToken = default)
    {
        string waiting = BudgetAskAnswer.Waiting.Wire();
        var documents = await _asks.Find(stored => stored.Answer == waiting).SortBy(stored => stored.AskedAt)
            .ToListAsync(cancellationToken);
        return [.. documents.Select(document => document.ToAsk())];
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(string session, string budgetId, CancellationToken cancellationToken = default)
    {
        string id = BudgetAskDocument.IdOf(session, budgetId);
        await _asks.DeleteOneAsync(stored => stored.Id == id, cancellationToken);
    }
}
