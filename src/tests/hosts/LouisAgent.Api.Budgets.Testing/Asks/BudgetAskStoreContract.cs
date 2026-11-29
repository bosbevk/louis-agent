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

    /// <summary>
    /// An ask is answered once (FX273): an approval and a refusal at once, and exactly one is kept, an approval with
    /// one more grant.
    /// </summary>
    public static async Task AnAsk_IsAnsweredOnce(IBudgetAskStore store)
    {
        await store.SaveAsync(Waiting());

        var answers = await Task.WhenAll(
            Task.Run(() => store.TryAnswerAsync("s1", "chat-cap", BudgetAskAnswer.Approved)),
            Task.Run(() => store.TryAnswerAsync("s1", "chat-cap", BudgetAskAnswer.Refused)));
        var kept = await store.FindAsync("s1", "chat-cap");

        Assert.Multiple(() =>
        {
            Assert.That(answers.Count(answer => answer is not null), Is.EqualTo(1));
            Assert.That(kept, Is.EqualTo(answers.Single(answer => answer is not null)));
            Assert.That(kept?.Grants, Is.EqualTo(kept?.Answer == BudgetAskAnswer.Approved ? 1 : 0));
        });
    }

    /// <summary>Only a waiting ask is answered: one answered already, or never made, isn't.</summary>
    public static async Task OnlyAWaitingAsk_IsAnswered(IBudgetAskStore store)
    {
        await store.SaveAsync(Waiting() with { Answer = BudgetAskAnswer.Refused });

        var again = await store.TryAnswerAsync("s1", "chat-cap", BudgetAskAnswer.Approved);
        var never = await store.TryAnswerAsync("s2", "chat-cap", BudgetAskAnswer.Approved);

        Assert.Multiple(async () =>
        {
            Assert.That(again, Is.Null);
            Assert.That(never, Is.Null);
            Assert.That((await store.FindAsync("s1", "chat-cap"))?.Answer, Is.EqualTo(BudgetAskAnswer.Refused));
        });
    }

    /// <summary>
    /// A grant is given once for the grants seen (FX273): two at once for the same count, and one is given; the next
    /// count gives the next grant.
    /// </summary>
    public static async Task AGrant_IsGivenOnce_ForTheGrantsSeen(IBudgetAskStore store)
    {
        var given = await Task.WhenAll(
            Task.Run(() => store.TryGrantAsync("s1", "chat-cap", 0, Noon)),
            Task.Run(() => store.TryGrantAsync("s1", "chat-cap", 0, Noon)));
        bool next = await store.TryGrantAsync("s1", "chat-cap", 1, Noon);

        Assert.Multiple(async () =>
        {
            Assert.That(given.Count(granted => granted), Is.EqualTo(1));
            Assert.That(next, Is.True);
            Assert.That(await store.FindAsync("s1", "chat-cap"),
                Is.EqualTo(new BudgetAsk("s1", "chat-cap", BudgetAskAnswer.Approved, 2, Noon)));
        });
    }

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
