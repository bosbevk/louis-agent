using LouisAgent.Api.Contracts.Budgets;
using MongoDB.Driver;

namespace LouisAgent.Api.Budgets.Store.Mongo;

/// <summary>
/// Keeps budgets in MongoDB, in the database the host keeps its chats in, so a restart doesn't lose them. On Azure
/// that's the chats' DocumentDB cluster, which speaks MongoDB's protocol.
/// </summary>
/// <remarks>
/// One of the strategies behind <see cref="IBudgetStore" />, on a typed collection (ADR 0048). A budget's id is the
/// document's, so a save is a replace with upsert: the id's place is taken whether it held a budget or not, as the
/// in-memory store does. The list sorts by id in the query, so both stores list alike.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0048-mongo-through-records.md">ADR 0048: MongoDB goes through records</seealso>
internal sealed class MongoBudgetStore(IMongoDatabase database) : IBudgetStore
{
    private readonly IMongoCollection<BudgetDocument> _budgets = database.GetCollection<BudgetDocument>("budgets");

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Budget>> ListAsync(CancellationToken cancellationToken = default)
    {
        var documents = await _budgets.Find(FilterDefinition<BudgetDocument>.Empty).SortBy(stored => stored.Id)
            .ToListAsync(cancellationToken);
        return [.. documents.Select(document => document.ToBudget())];
    }

    /// <inheritdoc/>
    public async Task SaveAsync(Budget budget, CancellationToken cancellationToken = default)
    {
        var document = BudgetDocument.Of(budget);
        await _budgets.ReplaceOneAsync(stored => stored.Id == document.Id, document,
            new ReplaceOptions { IsUpsert = true }, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        await _budgets.DeleteOneAsync(stored => stored.Id == id, cancellationToken);
}
