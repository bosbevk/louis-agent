using Microsoft.AspNetCore.Http;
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

namespace LouisAgent.Api.Budgets.Tests.Asks;

/// <summary>
/// A chat's own ask routes: where its ask stands, and going on. The owner's own chat at an ask budget may go
/// on at once, which grants one more of the limit; a visitor's waits for the owner's approval; a chat under every
/// limit has nothing to go on from, and one that is gone isn't found.
/// </summary>
public class BudgetAskHandlersTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    /// <summary>A chat's budget for everyone that asks at ten cents.</summary>
    private static readonly Budget AskCap =
        new("chat-cap", BudgetFor.Everyone, BudgetScope.Session, 0.10m, [], BudgetAction.Ask);

    /// <summary>The owner's own chat, opened with the site's key.</summary>
    private static readonly ChatFacts OwnersChat = new("s1", false, UsageTags.None);

    /// <summary>A visitor's chat, one the open door let in.</summary>
    private static readonly ChatFacts VisitorsChat = new("s1", true, new UsageTags(null, null, OpenDoor.LedgerService));

    /// <summary>The handlers over the ask budget, the asks given, this chat, and what it has spent.</summary>
    private static async Task<BudgetAskHandlers> HandlersAsync(IBudgetAskStore asks, ChatFacts chat, decimal spent)
    {
        var budgets = new InMemoryBudgetStore();
        await budgets.SaveAsync(AskCap);
        var clock = new FixedClock();
        var tally = new SpendTally(new ListUsageSink(), clock, PriceTable.Empty);
        tally.Seed([SpentIn(chat, spent)]);
        return new BudgetAskHandlers(new BudgetCheck(budgets, tally, clock, asks), asks, new KnownChats(chat), clock);
    }

    /// <summary>A priced request of today in the chat, tagged as the chat is.</summary>
    private static UsageRecord SpentIn(ChatFacts chat, decimal usd) =>
        new(Now, 1, UsagePurpose.Turn, "api", chat.Session, 1, null, null, chat.Tags.Service, "claude-haiku-5-5",
            new UsageTokens(10, null, null, 5, null), 1, "stop", new UsageCost("USD", usd, "2026-11-01"));

    /// <summary>The request the routes are called with; the chats the test knows answer to anyone.</summary>
    private static readonly HttpContext Caller = new DefaultHttpContext();

    /// <summary>Where the chat's ask stands, as the route answers.</summary>
    private static async Task<BudgetAskState?> StateAsync(BudgetAskHandlers handlers, string chat = "s1") =>
        ((await handlers.StateAsync(chat, Caller, CancellationToken.None)).Result
            as JsonHttpResult<BudgetAskReply>)?.Value
        ?.State;

    /// <summary>What going on answered.</summary>
    private static async Task<object> GoOnAsync(BudgetAskHandlers handlers, string chat = "s1") =>
        (await handlers.GoOnAsync(chat, Caller, CancellationToken.None)).Result;

    /// <summary>The owner's own chat at an ask budget may go on, which grants it one more limit, once.</summary>
    [Test]
    public async Task TheOwnersChat_AtTheLimit_GoesOn_WithOneMoreGrant()
    {
        var asks = new InMemoryBudgetAskStore();
        var handlers = await HandlersAsync(asks, OwnersChat, 0.11m);

        var before = await StateAsync(handlers);
        var goes = await GoOnAsync(handlers);
        var again = await GoOnAsync(handlers);

        Assert.Multiple(async () =>
        {
            Assert.That(before, Is.EqualTo(BudgetAskState.GoOn));
            Assert.That(goes, Is.TypeOf<NoContent>());
            Assert.That(await asks.FindAsync("s1", "chat-cap"),
                Is.EqualTo(new BudgetAsk("s1", "chat-cap", BudgetAskAnswer.Approved, 1, Now)));
            Assert.That(again, Is.TypeOf<JsonHttpResult<ApiError>>(), "the new limit isn't reached, so no more grants");
        });
    }

    /// <summary>A visitor whose ask waits is told so, and may not go on before the owner agrees.</summary>
    [Test]
    public async Task AVisitorWaiting_IsToldSo_AndMayNotGoOn()
    {
        var asks = new InMemoryBudgetAskStore();
        await asks.SaveAsync(new BudgetAsk("s1", "chat-cap", BudgetAskAnswer.Waiting, 0, Now));
        var handlers = await HandlersAsync(asks, VisitorsChat, 0.11m);

        var state = await StateAsync(handlers);
        var goes = await GoOnAsync(handlers);

        Assert.Multiple(async () =>
        {
            Assert.That(state, Is.EqualTo(BudgetAskState.Waiting));
            Assert.That(goes, Is.TypeOf<JsonHttpResult<ApiError>>());
            Assert.That((await asks.FindAsync("s1", "chat-cap"))?.Grants, Is.Zero, "a visitor grants nothing");
        });
    }

    /// <summary>A visitor the owner refused is told so.</summary>
    [Test]
    public async Task AVisitorRefused_IsToldSo()
    {
        var asks = new InMemoryBudgetAskStore();
        await asks.SaveAsync(new BudgetAsk("s1", "chat-cap", BudgetAskAnswer.Refused, 0, Now));

        Assert.That(await StateAsync(await HandlersAsync(asks, VisitorsChat, 0.11m)),
            Is.EqualTo(BudgetAskState.Refused));
    }

    /// <summary>A visitor the owner approved may go on.</summary>
    [Test]
    public async Task AVisitorApproved_MayGoOn()
    {
        var asks = new InMemoryBudgetAskStore();
        await asks.SaveAsync(new BudgetAsk("s1", "chat-cap", BudgetAskAnswer.Approved, 1, Now));
        var handlers = await HandlersAsync(asks, VisitorsChat, 0.11m);

        var state = await StateAsync(handlers);
        var goes = await GoOnAsync(handlers);

        Assert.Multiple(() =>
        {
            Assert.That(state, Is.EqualTo(BudgetAskState.GoOn));
            Assert.That(goes, Is.TypeOf<NoContent>());
        });
    }

    /// <summary>
    /// A visitor the owner approved may go on even while the chat is still over its new limit, as when it had spent
    /// more than the budget before the budget was set: the next turn then asks the owner again.
    /// </summary>
    [Test]
    public async Task AVisitorApproved_ButStillOverItsNewLimit_MayGoOn()
    {
        var asks = new InMemoryBudgetAskStore();
        await asks.SaveAsync(new BudgetAsk("s1", "chat-cap", BudgetAskAnswer.Approved, 1, Now));
        var handlers = await HandlersAsync(asks, VisitorsChat, 0.50m);

        var state = await StateAsync(handlers);
        var goes = await GoOnAsync(handlers);

        Assert.Multiple(() =>
        {
            Assert.That(state, Is.EqualTo(BudgetAskState.GoOn));
            Assert.That(goes, Is.TypeOf<NoContent>());
        });
    }

    /// <summary>A chat under every limit has nothing to ask, and nothing to go on from.</summary>
    [Test]
    public async Task AChatUnderItsLimit_HasNothingToGoOnFrom()
    {
        var handlers = await HandlersAsync(new InMemoryBudgetAskStore(), OwnersChat, 0.01m);

        var state = await StateAsync(handlers);
        var goes = await GoOnAsync(handlers);

        Assert.Multiple(() =>
        {
            Assert.That(state, Is.EqualTo(BudgetAskState.None));
            Assert.That(goes, Is.TypeOf<JsonHttpResult<ApiError>>());
        });
    }

    /// <summary>A chat that is gone isn't found, on either route.</summary>
    [Test]
    public async Task AChatThatIsGone_IsNotFound()
    {
        var handlers = await HandlersAsync(new InMemoryBudgetAskStore(), OwnersChat, 0.11m);

        var state = (await handlers.StateAsync("sess_gone", Caller, CancellationToken.None)).Result;
        var goes = await GoOnAsync(handlers, "sess_gone");

        Assert.Multiple(() =>
        {
            Assert.That(state, Is.TypeOf<NotFound>());
            Assert.That(goes, Is.TypeOf<NotFound>());
        });
    }

    /// <summary>A clock that always says the test's own time.</summary>
    private sealed class FixedClock : TimeProvider
    {
        /// <summary>The test's time.</summary>
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
