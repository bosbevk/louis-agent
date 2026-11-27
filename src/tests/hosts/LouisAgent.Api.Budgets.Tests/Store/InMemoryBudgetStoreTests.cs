using LouisAgent.Api.Budgets.Store;
using LouisAgent.Api.Budgets.Testing.Store;

namespace LouisAgent.Api.Budgets.Tests.Store;

/// <summary>
/// The in-memory budget store keeps the contract every budget store keeps (<see cref="BudgetStoreContract" />), each
/// check on a store of its own.
/// </summary>
public class InMemoryBudgetStoreTests
{
    /// <summary>A saved budget is listed as it was saved.</summary>
    [Test]
    public Task ASavedBudget_IsListedAsItWasSaved() =>
        BudgetStoreContract.ASavedBudget_IsListedAsItWasSaved(new InMemoryBudgetStore());

    /// <summary>Saving under a kept id changes that budget.</summary>
    [Test]
    public Task SavingUnderAKeptId_ChangesIt() =>
        BudgetStoreContract.SavingUnderAKeptId_ChangesIt(new InMemoryBudgetStore());

    /// <summary>The budgets come by id.</summary>
    [Test]
    public Task TheBudgets_AreListedById() => BudgetStoreContract.TheBudgets_AreListedById(new InMemoryBudgetStore());

    /// <summary>A delete forgets the budget.</summary>
    [Test]
    public Task ADelete_ForgetsTheBudget() => BudgetStoreContract.ADelete_ForgetsTheBudget(new InMemoryBudgetStore());
}
