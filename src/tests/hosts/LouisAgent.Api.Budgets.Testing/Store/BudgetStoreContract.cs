using LouisAgent.Api.Budgets.Store;
using LouisAgent.Api.Contracts.Budgets;

namespace LouisAgent.Api.Budgets.Testing.Store;

/// <summary>
/// What every budget store keeps: a saved budget is listed as it was saved, saving under a kept id changes it, the
/// list comes by id, and a delete forgets one, an unknown id being no error. One contract, run on each store by its
/// own fixture: the in-memory one in the unit tests, MongoDB in the integration tests.
/// </summary>
/// <remarks>
/// A static class of checks, not an abstract fixture, as the session store's contract is: the store's types are
/// internal, and a fixture NUnit runs must be public, so each store's public fixture calls these with its own store.
/// </remarks>
internal static class BudgetStoreContract
{
    /// <summary>A day's budget for each visitor: half a dollar, warned at 80%, then stop.</summary>
    private static Budget VisitorDay(string id = "visitor-day") =>
        new(id, BudgetFor.EachVisitor, BudgetScope.Day, 0.50m, [0.8m], BudgetAction.Stop);

    /// <summary>A saved budget is listed as it was saved, its warnings too.</summary>
    public static async Task ASavedBudget_IsListedAsItWasSaved(IBudgetStore store)
    {
        await store.SaveAsync(VisitorDay());

        var listed = await store.ListAsync();

        Assert.That(listed, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(listed[0] with { WarnAt = [] }, Is.EqualTo(VisitorDay() with { WarnAt = [] }));
            Assert.That(listed[0].WarnAt, Is.EqualTo(new[] { 0.8m }));
        });
    }

    /// <summary>Saving under a kept id changes that budget; it isn't kept twice.</summary>
    public static async Task SavingUnderAKeptId_ChangesIt(IBudgetStore store)
    {
        await store.SaveAsync(VisitorDay());

        await store.SaveAsync(VisitorDay() with { LimitUsd = 2m });

        var listed = await store.ListAsync();
        Assert.That(listed.Select(budget => budget.LimitUsd), Is.EqualTo(new[] { 2m }));
    }

    /// <summary>The budgets come by id, whatever order they were saved in, so every store lists them alike.</summary>
    public static async Task TheBudgets_AreListedById(IBudgetStore store)
    {
        await store.SaveAsync(VisitorDay("month"));
        await store.SaveAsync(VisitorDay("day"));

        var listed = await store.ListAsync();

        Assert.That(listed.Select(budget => budget.Id), Is.EqualTo(new[] { "day", "month" }));
    }

    /// <summary>A delete forgets the budget, and an id the store never had is no error.</summary>
    public static async Task ADelete_ForgetsTheBudget(IBudgetStore store)
    {
        await store.SaveAsync(VisitorDay());

        await store.DeleteAsync("visitor-day");
        await store.DeleteAsync("never-kept");

        Assert.That(await store.ListAsync(), Is.Empty);
    }
}
