using LouisAgent.Api.Budgets.Asks;
using LouisAgent.Api.Budgets.Testing.Asks;

namespace LouisAgent.Api.Budgets.Tests.Asks;

/// <summary>
/// The in-memory ask store keeps the contract every ask store keeps (<see cref="BudgetAskStoreContract" />), each
/// check on a store of its own.
/// </summary>
public class InMemoryBudgetAskStoreTests
{
    /// <summary>An ask is found by its chat and budget.</summary>
    [Test]
    public Task AnAsk_IsFoundByItsChatAndBudget() =>
        BudgetAskStoreContract.AnAsk_IsFoundByItsChatAndBudget(new InMemoryBudgetAskStore());

    /// <summary>Saving the same chat and budget changes the ask.</summary>
    [Test]
    public Task SavingTheSamePair_ChangesTheAsk() =>
        BudgetAskStoreContract.SavingTheSamePair_ChangesTheAsk(new InMemoryBudgetAskStore());

    /// <summary>Only the waiting asks are listed, the oldest first.</summary>
    [Test]
    public Task OnlyTheWaiting_AreListed_OldestFirst() =>
        BudgetAskStoreContract.OnlyTheWaiting_AreListed_OldestFirst(new InMemoryBudgetAskStore());

    /// <summary>A delete forgets the ask.</summary>
    [Test]
    public Task ADelete_ForgetsTheAsk() => BudgetAskStoreContract.ADelete_ForgetsTheAsk(new InMemoryBudgetAskStore());

    /// <summary>An ask is answered once, two answers at once.</summary>
    [Test]
    public Task AnAsk_IsAnsweredOnce() => BudgetAskStoreContract.AnAsk_IsAnsweredOnce(new InMemoryBudgetAskStore());

    /// <summary>Only a waiting ask is answered.</summary>
    [Test]
    public Task OnlyAWaitingAsk_IsAnswered() =>
        BudgetAskStoreContract.OnlyAWaitingAsk_IsAnswered(new InMemoryBudgetAskStore());

    /// <summary>A grant is given once for the grants seen.</summary>
    [Test]
    public Task AGrant_IsGivenOnce_ForTheGrantsSeen() =>
        BudgetAskStoreContract.AGrant_IsGivenOnce_ForTheGrantsSeen(new InMemoryBudgetAskStore());
}
