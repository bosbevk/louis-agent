using System.Collections.Concurrent;
using LouisAgent.Api.Contracts.Budgets;

namespace LouisAgent.Api.Budgets.Store;

/// <summary>
/// Keeps budgets in this process's memory: what a test and a host with no database use. A restart forgets them;
/// MongoDB is the store that outlives one.
/// </summary>
/// <remarks>
/// One of the strategies behind <see cref="IBudgetStore" />. A budget is a record, so keeping it by id is all a save
/// needs: a second save under the same id simply takes the first one's place, as MongoDB's replace does.
/// </remarks>
internal sealed class InMemoryBudgetStore : IBudgetStore
{
    private readonly ConcurrentDictionary<string, Budget> _budgets = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public Task<IReadOnlyList<Budget>> ListAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Budget> listed = [.. _budgets.Values.OrderBy(budget => budget.Id, StringComparer.Ordinal)];
        return Task.FromResult(listed);
    }

    /// <inheritdoc/>
    public Task SaveAsync(Budget budget, CancellationToken cancellationToken = default)
    {
        _budgets[budget.Id] = budget;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        _budgets.TryRemove(id, out _);
        return Task.CompletedTask;
    }
}
