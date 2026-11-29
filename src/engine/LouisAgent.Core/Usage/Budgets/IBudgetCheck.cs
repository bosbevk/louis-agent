using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Core.Usage.Budgets;

/// <summary>
/// Asked before every model request whether it may go: what the turn's budgets say about what has been spent so far.
/// A host puts one on a turn's <see cref="UsageScope"/>; the engine never knows whose budgets they are.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0027-engine-identities-and-packs.md">ADR 0027: engine, identities and packs</seealso>
public interface IBudgetCheck
{
    /// <summary>Whether the next request of this scope may go, and the warnings passed on the way.</summary>
    ValueTask<BudgetVerdict> BeforeAsync(UsageScope scope, CancellationToken cancellationToken);
}
