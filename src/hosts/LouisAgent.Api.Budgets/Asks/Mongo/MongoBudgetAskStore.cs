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
