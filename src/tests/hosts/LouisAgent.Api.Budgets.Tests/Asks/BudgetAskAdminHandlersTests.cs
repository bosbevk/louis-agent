using LouisAgent.Api.Budgets.Asks;
using LouisAgent.Api.Budgets.Check;
using LouisAgent.Api.Budgets.Store;
using LouisAgent.Api.Budgets.Testing.Asks;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions.Facts;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Api.Budgets.Tests.Asks;

/// <summary>
/// The admin's ask routes (F7.3): the asks waiting for the site's owner, each with what its chat spent, and
/// approving or refusing one. An ask is answered once; one nobody made isn't found; a gone chat's ask is dropped.
/// </summary>
public class BudgetAskAdminHandlersTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    /// <summary>A chat's budget for everyone that asks at ten cents.</summary>
    private static readonly Budget AskCap =
        new("chat-cap", BudgetFor.Everyone, BudgetScope.Session, 0.10m, [], BudgetAction.Ask);

    /// <summary>A visitor's chat, one the open door let in.</summary>
    private static readonly ChatFacts Visitor = new("s1", true, new UsageTags(null, null, OpenDoor.LedgerService));

    /// <summary>The asks waiting on the owner: the visitor's, at the ask budget.</summary>
    private static readonly BudgetAsk Waiting = new("s1", "chat-cap", BudgetAskAnswer.Waiting, 0, Now);

    /// <summary>
    /// The admin's handlers over the ask budget, the asks given, the chats there, and the visitor's 11 cents.
    /// </summary>
    private static async Task<BudgetAskAdminHandlers> HandlersAsync(IBudgetAskStore asks, params ChatFacts[] chats)
    {
        var budgets = new InMemoryBudgetStore();
        await budgets.SaveAsync(AskCap);
        // The test's own day, so the visitor's spend is in the window whatever day the test runs.
        var clock = new FakeTimeProvider(Now);
        var tally = new SpendTally(new ListUsageSink(), clock, PriceTable.Empty);
        tally.Seed([
            new UsageRecord(Now, 1, UsagePurpose.Turn, "api", "s1", 1, null, null, OpenDoor.LedgerService,
                "claude-haiku-5-5", new UsageTokens(10, null, null, 5, null), 1, "stop",
                new UsageCost("USD", 0.11m, "2026-11-01"))
        ]);
        return new BudgetAskAdminHandlers(new BudgetCheck(budgets, tally, clock, asks), asks, new KnownChats(chats));
    }

    /// <summary>The asks a store holds, saved first.</summary>
    private static async Task<InMemoryBudgetAskStore> AsksOf(params BudgetAsk[] kept)
    {
        var asks = new InMemoryBudgetAskStore();
        foreach (var ask in kept) await asks.SaveAsync(ask);
        return asks;
    }

    /// <summary>The waiting list shows each waiting ask, with what its chat spent at the budget; no other.</summary>
    [Test]
    public async Task TheWaitingList_ShowsEachWaitingAsk_WithWhatItsChatSpent()
    {
        var approved = new BudgetAsk("s2", "chat-cap", BudgetAskAnswer.Approved, 1, Now);
        var handlers = await HandlersAsync(await AsksOf(Waiting, approved), Visitor, Visitor with { Session = "s2" });

        var listed = (await handlers.WaitingAsync(CancellationToken.None)).Value?.Asks;

        Assert.That(listed, Is.EqualTo(new[] { new WaitingBudgetAsk("s1", "chat-cap", 0, Now, 0.11m) }));
    }

    /// <summary>A gone chat's ask is left out of the list, and dropped.</summary>
    [Test]
    public async Task AGoneChatsAsk_IsLeftOut_AndDropped()
    {
        var asks = await AsksOf(Waiting);
        var handlers = await HandlersAsync(asks);

        var listed = (await handlers.WaitingAsync(CancellationToken.None)).Value?.Asks;

        Assert.Multiple(async () =>
        {
            Assert.That(listed, Is.Empty);
            Assert.That(await asks.FindAsync("s1", "chat-cap"), Is.Null);
        });
    }

    /// <summary>
    /// Approving gives the chat one more of the limit; approving again is refused, since it no longer waits.
    /// </summary>
    [Test]
    public async Task Approving_GivesOneMoreLimit_Once()
    {
        var asks = await AsksOf(Waiting);
        var handlers = await HandlersAsync(asks, Visitor);

        var approved = (await handlers.ApproveAsync("s1", "chat-cap", CancellationToken.None)).Result;
        var again = (await handlers.ApproveAsync("s1", "chat-cap", CancellationToken.None)).Result;

        Assert.Multiple(async () =>
        {
            Assert.That(approved, Is.TypeOf<NoContent>());
            Assert.That(again, Is.TypeOf<JsonHttpResult<ApiError>>());
            Assert.That(await asks.FindAsync("s1", "chat-cap"),
                Is.EqualTo(Waiting with
                {
                    Answer = BudgetAskAnswer.Approved,
                    Grants = 1
                }));
        });
    }

    /// <summary>Refusing keeps the chat at its limit, its grants as they were.</summary>
    [Test]
    public async Task Refusing_KeepsTheChatAtItsLimit()
    {
        var asks = await AsksOf(Waiting);
        var handlers = await HandlersAsync(asks, Visitor);

        var refused = (await handlers.RefuseAsync("s1", "chat-cap", CancellationToken.None)).Result;

        Assert.Multiple(async () =>
        {
            Assert.That(refused, Is.TypeOf<NoContent>());
            Assert.That(await asks.FindAsync("s1", "chat-cap"),
                Is.EqualTo(Waiting with { Answer = BudgetAskAnswer.Refused }));
        });
    }

    /// <summary>An ask nobody made isn't found, and neither is a gone chat's, which is dropped.</summary>
    [Test]
    public async Task AnAskNobodyMade_OrAGoneChatsAsk_IsNotFound()
    {
        var asks = await AsksOf(Waiting);
        var handlers = await HandlersAsync(asks);

        var nobodys = (await handlers.ApproveAsync("s1", "other-cap", CancellationToken.None)).Result;
        var gone = (await handlers.RefuseAsync("s1", "chat-cap", CancellationToken.None)).Result;

        Assert.Multiple(async () =>
        {
            Assert.That(nobodys, Is.TypeOf<NotFound>());
            Assert.That(gone, Is.TypeOf<NotFound>());
            Assert.That(await asks.FindAsync("s1", "chat-cap"), Is.Null);
        });
    }
}
