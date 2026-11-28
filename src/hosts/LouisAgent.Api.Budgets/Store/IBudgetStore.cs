using LouisAgent.Api.Contracts.Budgets;

namespace LouisAgent.Api.Budgets.Store;

/// <summary>
/// Where a host keeps the budgets its admin sets, so a restart doesn't lose them: listed, added or changed by id, and
/// removed.
/// </summary>
/// <remarks>
/// Separated Interface with a Strategy per store, the session store's shape (<c>ISessionStore</c>): in memory for tests
/// and a host with no database, MongoDB for production (Azure's DocumentDB on Azure), picked by the same setting, so
/// nothing that reads a budget knows which.
/// </remarks>
internal interface IBudgetStore
{
    /// <summary>Every budget kept, by id.</summary>
    Task<IReadOnlyList<Budget>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Keeps a budget: a new id adds it, a kept one is changed to it.</summary>
    Task SaveAsync(Budget budget, CancellationToken cancellationToken = default);

    /// <summary>Forgets a budget; an id the store doesn't have is no error.</summary>
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}
