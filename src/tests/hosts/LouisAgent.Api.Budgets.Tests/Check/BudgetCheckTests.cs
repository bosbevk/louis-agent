using LouisAgent.Api.Budgets.Asks;
using LouisAgent.Api.Budgets.Check;
using LouisAgent.Api.Contracts.Budgets.Asks;
using LouisAgent.Api.Budgets.Store;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;

namespace LouisAgent.Api.Budgets.Tests.Check;

/// <summary>
/// The budgets' check (F7.2 step 3): which budgets a turn's scope falls under, what each one's total has spent, a
/// warning once per threshold, and at the limit a stop for a stop or an ask budget and a last warning for a warn one.
/// </summary>
public class BudgetCheckTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    /// <summary>A chat's budget for everyone: ten cents, warned at half, then stop.</summary>
    private static readonly Budget ChatCap =
        new("chat-cap", BudgetFor.Everyone, BudgetScope.Session, 0.10m, [0.5m], BudgetAction.Stop);

    /// <summary>The check over a store holding the budgets, and a running total with the spending given.</summary>
    private static async Task<BudgetCheck> CheckWithAsync(Budget[] budgets, params UsageRecord[] spent)
    {
        var store = new InMemoryBudgetStore();
        foreach (var budget in budgets) await store.SaveAsync(budget);
        var clock = new FixedClock(Now);
        var tally = new SpendTally(new ListUsageSink(), clock, PriceTable.Empty);
        tally.Seed(spent);
        return new BudgetCheck(store, tally, clock);
    }

    /// <summary>A clock that always says the test's own time.</summary>
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        /// <summary>The test's time, which a test may move on.</summary>
        public DateTimeOffset Now { get; set; } = now;

        /// <summary>The test's time.</summary>
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>A priced request of today, in the session and with the tags given.</summary>
    private static UsageRecord Spent(decimal usd, string session = "s1", string? run = null,
        string? service = null, string? visitor = null) =>
        new(Now, 1, UsagePurpose.Turn, "api", session, 1, null, run, service, "claude-haiku-5-5",
            new UsageTokens(10, null, null, 5, null), 1, "stop", new UsageCost("USD", usd, "2026-11-01"),
            Visitor: visitor);

    /// <summary>What the check says about the next request of a turn in the session and with the tags given.</summary>
    private static async Task<BudgetVerdict> AskAsync(BudgetCheck check, string session = "s1", string? run = null,
        string? service = null, string? visitor = null)
    {
        var tags = new UsageTags(null, run, service, Visitor: visitor);
        using var turn = UsageScope.Begin(host: "api", session: session, turn: 1, tags: tags);
        return await check.BeforeAsync(turn, CancellationToken.None);
    }

    /// <summary>Under every limit and every warning, the request simply goes.</summary>
    [Test]
    public async Task UnderTheLimit_TheRequestGoes()
    {
        var check = await CheckWithAsync([ChatCap], Spent(0.02m));

        var verdict = await AskAsync(check);

        Assert.Multiple(() =>
        {
            Assert.That(verdict.Stop, Is.Null);
            Assert.That(verdict.Warnings, Is.Empty);
        });
    }

    /// <summary>A stop budget at its limit stops, naming itself, what was spent and its limit.</summary>
    [Test]
    public async Task AStopBudget_AtItsLimit_Stops()
    {
        var check = await CheckWithAsync([ChatCap], Spent(0.07m), Spent(0.04m));

        var verdict = await AskAsync(check);

        Assert.That(verdict.Stop, Is.EqualTo(new BudgetReached("chat-cap", 0.11m, 0.10m, null)));
    }

    /// <summary>An ask budget stops as a stop budget does, until asking to go on is built (F7.3).</summary>
    [Test]
    public async Task AnAskBudget_AtItsLimit_StopsToo()
    {
        var check = await CheckWithAsync([ChatCap with { Action = BudgetAction.Ask }], Spent(0.10m));

        Assert.That((await AskAsync(check)).Stop?.BudgetId, Is.EqualTo("chat-cap"));
    }

    /// <summary>A warn budget at its limit goes on, with a last warning at the whole limit.</summary>
    [Test]
    public async Task AWarnBudget_AtItsLimit_GoesOn_WithAWarningAtTheWhole()
    {
        var warnOnly = ChatCap with
        {
            Action = BudgetAction.Warn,
            WarnAt = []
        };
        var check = await CheckWithAsync([warnOnly], Spent(0.12m));

        var verdict = await AskAsync(check);

        Assert.Multiple(() =>
        {
            Assert.That(verdict.Stop, Is.Null);
            Assert.That(verdict.Warnings.Select(warning => warning.Fraction), Is.EqualTo(new[] { 1m }));
        });
    }

    /// <summary>A threshold passed warns once, not at every request after it.</summary>
    [Test]
    public async Task AThresholdPassed_WarnsOnce()
    {
        var check = await CheckWithAsync([ChatCap], Spent(0.06m));

        var first = await AskAsync(check);
        var second = await AskAsync(check);

        Assert.Multiple(() =>
        {
            Assert.That(first.Warnings, Is.EqualTo(new[] { new BudgetWarning("chat-cap", 0.5m, 0.06m, 0.10m, true) }));
            Assert.That(second.Warnings, Is.Empty);
        });
    }

    /// <summary>Each chat has its own total, so one chat's spending stops no other.</summary>
    [Test]
    public async Task AChatsBudget_ReadsThatChatAlone()
    {
        var check = await CheckWithAsync([ChatCap], Spent(0.20m, session: "s1"));

        Assert.That((await AskAsync(check, session: "s2")).Stop, Is.Null);
    }

    /// <summary>A day's budget at its limit says it opens again at the next midnight, UTC.</summary>
    [Test]
    public async Task ADaysBudget_SaysWhenItOpensAgain()
    {
        var day = new Budget("day", BudgetFor.Everyone, BudgetScope.Day, 1.00m, [], BudgetAction.Stop);
        var check = await CheckWithAsync([day], Spent(0.60m, session: "s1"), Spent(0.50m, session: "s2"));

        var verdict = await AskAsync(check, session: "s3");

        Assert.That(verdict.Stop?.OpensAt, Is.EqualTo(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)));
    }

    /// <summary>A month's budget opens again on the first of the next month.</summary>
    [Test]
    public async Task AMonthsBudget_OpensOnTheFirstOfTheNext()
    {
        var month = new Budget("month", BudgetFor.Everyone, BudgetScope.Month, 1.00m, [], BudgetAction.Stop);
        var check = await CheckWithAsync([month], Spent(1.00m));

        Assert.That((await AskAsync(check)).Stop?.OpensAt,
            Is.EqualTo(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)));
    }

    /// <summary>A budget for the visitors leaves a session the open door didn't open alone, the admin's own.</summary>
    [Test]
    public async Task AVisitorsBudget_LeavesTheAdminsChatsAlone()
    {
        var visitors = new Budget("visitors-day", BudgetFor.Visitors, BudgetScope.Day, 0.10m, [], BudgetAction.Stop);
        var check = await CheckWithAsync([visitors], Spent(0.20m, service: OpenDoor.LedgerService));

        var admins = await AskAsync(check, session: "admin");
        var visitors2 = await AskAsync(check, session: "v2", service: OpenDoor.LedgerService);

        Assert.Multiple(() =>
        {
            Assert.That(admins.Stop, Is.Null);
            Assert.That(visitors2.Stop?.BudgetId, Is.EqualTo("visitors-day"));
        });
    }

    /// <summary>
    /// A budget for each visitor reads that visitor's day, and its warning is theirs to see; a budget for everyone's
    /// month warns the admin, not the visitor.
    /// </summary>
    [Test]
    public async Task EachVisitorsWarning_IsTheirs_AndTheMonthsIsNot()
    {
        var visitorDay = new Budget("visitor-day", BudgetFor.EachVisitor, BudgetScope.Day, 0.50m, [0.8m],
            BudgetAction.Stop);
        var month = new Budget("month", BudgetFor.Everyone, BudgetScope.Month, 1.00m, [0.4m], BudgetAction.Stop);
        var check = await CheckWithAsync([visitorDay, month],
            Spent(0.45m, service: OpenDoor.LedgerService, visitor: "v1"));

        var verdict = await AskAsync(check, session: "s9", service: OpenDoor.LedgerService, visitor: "v1");

        Assert.That(verdict.Warnings.Select(warning => (warning.BudgetId, warning.ToTheVisitor)),
            Is.EquivalentTo(new[] { ("visitor-day", true), ("month", false) }));
    }

    /// <summary>A run's budget adds up the run's requests, across all its sessions.</summary>
    [Test]
    public async Task ARunsBudget_AddsUpTheWholeRun()
    {
        var run = new Budget("eval-run", BudgetFor.Everyone, BudgetScope.Run, 0.30m, [], BudgetAction.Stop);
        var check = await CheckWithAsync([run], Spent(0.20m, session: "a", run: "run-1"),
            Spent(0.15m, session: "b", run: "run-1"));

        Assert.That((await AskAsync(check, session: "c", run: "run-1")).Stop?.SpentUsd, Is.EqualTo(0.35m));
    }

    /// <summary>A budget saved after the check read the store applies once the check reads it again.</summary>
    [Test]
    public async Task ABudgetSavedLater_AppliesOnceTheCheckReadsTheStoreAgain()
    {
        var store = new InMemoryBudgetStore();
        var clock = new FixedClock(Now);
        var tally = new SpendTally(new ListUsageSink(), clock, PriceTable.Empty);
        tally.Seed([Spent(0.20m)]);
        var check = new BudgetCheck(store, tally, clock);
        var before = await AskAsync(check);

        await store.SaveAsync(ChatCap);
        await check.ReloadAsync();

        Assert.Multiple(async () =>
        {
            Assert.That(before.Stop, Is.Null);
            Assert.That((await AskAsync(check)).Stop?.BudgetId, Is.EqualTo("chat-cap"));
        });
    }

    /// <summary>
    /// Each budget's warnings and stops today are counted for the admin's page: a warning once, each stopped request,
    /// and none again once the day turns.
    /// </summary>
    [Test]
    public async Task EachBudgetsWarningsAndStops_AreCountedForTheDay()
    {
        var store = new InMemoryBudgetStore();
        await store.SaveAsync(ChatCap);
        var clock = new FixedClock(Now);
        var tally = new SpendTally(new ListUsageSink(), clock, PriceTable.Empty);
        tally.Seed([Spent(0.11m)]);
        var check = new BudgetCheck(store, tally, clock);

        await AskAsync(check);
        await AskAsync(check);
        var today = check.Today();
        clock.Now = Now.AddDays(1);
        var tomorrow = check.Today();

        Assert.Multiple(() =>
        {
            Assert.That(today, Is.EqualTo(new[] { new BudgetToday("chat-cap", 1, 2) }));
            Assert.That(tomorrow, Is.Empty);
        });
    }

    /// <summary>
    /// The day's counts say since when they were kept (FX271): from when the host started, on the day it started, and
    /// the whole day after that, since they live in memory and start again on a restart.
    /// </summary>
    [Test]
    public void TheDaysCounts_SaySinceWhen()
    {
        var clock = new FixedClock(Now);
        var check = new BudgetCheck(new InMemoryBudgetStore(), null, clock);

        var startDay = check.TodaySince();
        clock.Now = Now.AddDays(1);
        var nextDay = check.TodaySince();

        Assert.Multiple(() =>
        {
            Assert.That(startDay, Is.EqualTo(Now));
            Assert.That(nextDay, Is.Null, "the whole day");
        });
    }

    /// <summary>A chat's budget that asks at the limit (F7.3).</summary>
    private static readonly Budget AskCap = ChatCap with { Action = BudgetAction.Ask, WarnAt = [] };

    /// <summary>The check over this budget, these asks and this spending, at the test's time.</summary>
    private static async Task<BudgetCheck> AskingCheckAsync(IBudgetAskStore asks, params UsageRecord[] spent)
    {
        var store = new InMemoryBudgetStore();
        await store.SaveAsync(AskCap);
        var clock = new FixedClock(Now);
        var tally = new SpendTally(new ListUsageSink(), clock, PriceTable.Empty);
        tally.Seed(spent);
        return new BudgetCheck(store, tally, clock, asks);
    }

    /// <summary>
    /// A visitor's chat at an ask budget is stopped with a stop that asks, and a waiting ask is kept for the owner,
    /// once however often the chat tries.
    /// </summary>
    [Test]
    public async Task AVisitorAtAnAskBudget_IsStopped_AndTheOwnerIsAskedOnce()
    {
        var asks = new InMemoryBudgetAskStore();
        var check = await AskingCheckAsync(asks, Spent(0.11m, service: OpenDoor.LedgerService));

        var first = await AskAsync(check, service: OpenDoor.LedgerService);
        await AskAsync(check, service: OpenDoor.LedgerService);

        Assert.Multiple(async () =>
        {
            Assert.That(first.Stop?.Asks, Is.True);
            Assert.That(await asks.WaitingAsync(),
                Is.EqualTo(new[] { new BudgetAsk("s1", "chat-cap", BudgetAskAnswer.Waiting, 0, Now) }));
        });
    }

    /// <summary>The owner's own chat at an ask budget is stopped with a stop that asks, and nothing waits.</summary>
    [Test]
    public async Task TheOwnersChatAtAnAskBudget_IsStopped_WithNothingWaiting()
    {
        var asks = new InMemoryBudgetAskStore();
        var check = await AskingCheckAsync(asks, Spent(0.11m));

        var verdict = await AskAsync(check);

        Assert.Multiple(async () =>
        {
            Assert.That(verdict.Stop?.Asks, Is.True);
            Assert.That(await asks.WaitingAsync(), Is.Empty);
        });
    }

    /// <summary>Each grant gives the chat one more of the budget's limit; past that, it stops and asks again.</summary>
    [Test]
    public async Task EachGrant_GivesTheChatOneMoreLimit_AndPastItItAsksAgain()
    {
        var asks = new InMemoryBudgetAskStore();
        await asks.SaveAsync(new BudgetAsk("s1", "chat-cap", BudgetAskAnswer.Approved, 1, Now.AddHours(-1)));
        var underTwo = await AskingCheckAsync(asks, Spent(0.15m, service: OpenDoor.LedgerService));
        var overTwo = await AskingCheckAsync(asks, Spent(0.21m, service: OpenDoor.LedgerService));

        var goes = await AskAsync(underTwo, service: OpenDoor.LedgerService);
        var stops = await AskAsync(overTwo, service: OpenDoor.LedgerService);

        Assert.Multiple(async () =>
        {
            Assert.That(goes.Stop, Is.Null);
            Assert.That(stops.Stop?.LimitUsd, Is.EqualTo(0.20m));
            Assert.That(await asks.FindAsync("s1", "chat-cap"),
                Is.EqualTo(new BudgetAsk("s1", "chat-cap", BudgetAskAnswer.Waiting, 1, Now)));
        });
    }

    /// <summary>A stop budget's stop doesn't ask.</summary>
    [Test]
    public async Task AStopBudgetsStop_DoesntAsk()
    {
        var check = await CheckWithAsync([ChatCap], Spent(0.11m));

        Assert.That((await AskAsync(check)).Stop?.Asks, Is.False);
    }

    /// <summary>
    /// The check says whether it counts what is spent (FX275): with a ledger's running total it does, and with none
    /// its budgets stop nothing, which the page and the log say.
    /// </summary>
    [Test]
    public async Task TheCheck_SaysWhetherItCountsWhatIsSpent()
    {
        var counting = await CheckWithAsync([ChatCap]);
        var clock = new FixedClock(Now);
        var blind = new BudgetCheck(new InMemoryBudgetStore(), null, clock);

        Assert.Multiple(() =>
        {
            Assert.That(counting.Counted, Is.True);
            Assert.That(blind.Counted, Is.False);
        });
    }

    /// <summary>A host that keeps no ledger has nothing to add up, so nothing is stopped.</summary>
    [Test]
    public async Task WithNoLedger_NothingIsStopped()
    {
        var store = new InMemoryBudgetStore();
        await store.SaveAsync(ChatCap with { LimitUsd = 0.000001m });
        var check = new BudgetCheck(store, null, new FixedClock(Now));

        Assert.That((await AskAsync(check)).Stop, Is.Null);
    }
}
