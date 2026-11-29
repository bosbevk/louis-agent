using LouisAgent.Api.Budgets.Asks;
using LouisAgent.Api.Contracts.Budgets.Asks;

namespace LouisAgent.Api.Budgets.Testing.Asks;

/// <summary>
/// What every ask store keeps (F7.3): an ask is found by its chat and budget, saving the same pair changes it, only
/// the waiting ones are listed, the oldest first, and a delete forgets one, an unknown pair being no error. One
/// contract, run on each store by its own fixture: in memory in the unit tests, MongoDB in the integration tests.
/// </summary>
/// <remarks>
/// A static class of checks, as <c>BudgetStoreContract</c> is: the stores are internal, and a fixture NUnit runs
/// must be public, so each store's public fixture calls these with its own store.
/// </remarks>
internal static class BudgetAskStoreContract
{
    private static readonly DateTimeOffset Noon = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A chat's waiting ask on the chat budget, asked at the time given.</summary>
    private static BudgetAsk Waiting(string session = "s1", string budgetId = "chat-cap", DateTimeOffset? at = null) =>
        new(session, budgetId, BudgetAskAnswer.Waiting, 0, at ?? Noon);

    /// <summary>An ask is found by its chat and budget as it was saved; another pair finds none.</summary>
    public static async Task AnAsk_IsFoundByItsChatAndBudget(IBudgetAskStore store)
    {
        await store.SaveAsync(Waiting());

        var found = await store.FindAsync("s1", "chat-cap");
        var otherChat = await store.FindAsync("s2", "chat-cap");
        var otherBudget = await store.FindAsync("s1", "visitor-day");

        Assert.Multiple(() =>
        {
            Assert.That(found, Is.EqualTo(Waiting()));
            Assert.That(otherChat, Is.Null);
            Assert.That(otherBudget, Is.Null);
        });
    }

    /// <summary>Saving the same chat and budget changes the ask: answered, and given a grant.</summary>
    public static async Task SavingTheSamePair_ChangesTheAsk(IBudgetAskStore store)
    {
        await store.SaveAsync(Waiting());

        var approved = Waiting() with { Answer = BudgetAskAnswer.Approved, Grants = 1 };
        await store.SaveAsync(approved);

        Assert.That(await store.FindAsync("s1", "chat-cap"), Is.EqualTo(approved));
    }

    /// <summary>Only the waiting asks are listed for the owner, the oldest first.</summary>
    public static async Task OnlyTheWaiting_AreListed_OldestFirst(IBudgetAskStore store)
    {
        await store.SaveAsync(Waiting("late", at: Noon.AddHours(1)));
        await store.SaveAsync(Waiting("early", at: Noon));
        await store.SaveAsync(Waiting("refused") with { Answer = BudgetAskAnswer.Refused });

        var waiting = await store.WaitingAsync();

        Assert.That(waiting.Select(ask => ask.Session), Is.EqualTo(new[] { "early", "late" }));
    }

    /// <summary>A delete forgets the ask, and one never kept is no error.</summary>
    public static async Task ADelete_ForgetsTheAsk(IBudgetAskStore store)
    {
        await store.SaveAsync(Waiting());

        await store.DeleteAsync("s1", "chat-cap");
        await store.DeleteAsync("never", "kept");

        Assert.That(await store.FindAsync("s1", "chat-cap"), Is.Null);
    }
}
