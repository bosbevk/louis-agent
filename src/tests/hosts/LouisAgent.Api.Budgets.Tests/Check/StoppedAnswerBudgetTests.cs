using LouisAgent.Api.Budgets.Asks;
using LouisAgent.Api.Budgets.Check;
using LouisAgent.Api.Budgets.Store;
using LouisAgent.Api.Contracts.Budgets;
using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Reports;
using LouisAgent.Core.Usage.Sinks;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Api.Budgets.Tests.Check;

/// <summary>
/// A stopped answer brings a budget to its warnings and its limit at the most it can have cost, while every amount the
/// check hands on, and every figure a person reads, is still the known cost.
/// </summary>
public class StoppedAnswerBudgetTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    /// <summary>A visitor's chat, as its turns are tagged.</summary>
    private static readonly UsageTags Visitor = new(null, "run-1", OpenDoor.LedgerService, Visitor: "v1");

    /// <summary>A chat's budget: ten cents, warned at half, then stop.</summary>
    private static readonly Budget ChatCap =
        new("chat-cap", BudgetFor.Everyone, BudgetScope.Session, 0.10m, [0.5m], BudgetAction.Stop);

    /// <summary>A dollar for a million tokens of any kind, so a bound reads as its price.</summary>
    private static readonly PriceTable Prices = new()
    {
        Models = new Dictionary<string, ModelPrice>
        {
            ["claude-haiku-5-5"] = new()
            {
                Input = 1,
                Output = 1,
                CacheRead = 1,
                CacheWrite5m = 1,
                CacheWrite1h = 1,
            },
        },
    };

    /// <summary>One finished answer of two cents, and one stopped that can have cost this much.</summary>
    private static UsageRecord[] TwoCentsAndAStoppedAnswer(decimal most)
    {
        var finished = new UsageRecord(Now, 1, UsagePurpose.Turn, "api", "s1", 1, null, Visitor.Run, Visitor.Service,
            "claude-haiku-5-5", new UsageTokens(15_000, null, null, 5_000, null), 1, "stop", Visitor: Visitor.Visitor);
        var stopped = finished with
        {
            Tokens = new UsageTokens(null, null, null, null, null),
            Stop = "cancelled",
            Most = new UsageTokens((long)(most * 1_000_000m) - 10_000, null, null, 10_000, null),
        };
        return [finished, stopped];
    }

    /// <summary>The check over this budget, once the two answers are in the ledger, and that ledger.</summary>
    private static async Task<(BudgetCheck Check, ListUsageSink Ledger)> AfterAsync(
        Budget budget, decimal most, IBudgetAskStore? asks = null)
    {
        var budgets = new InMemoryBudgetStore();
        await budgets.SaveAsync(budget);
        var clock = new FakeTimeProvider(Now);
        var ledger = new ListUsageSink();
        var tally = new SpendTally(new PricingUsageSink(ledger, Prices), clock, Prices);
        foreach (var line in TwoCentsAndAStoppedAnswer(most)) tally.Record(line);
        return (new BudgetCheck(budgets, tally, clock, asks), ledger);
    }

    /// <summary>What the check says of the visitor's next request.</summary>
    private static async Task<BudgetVerdict> NextAsync(BudgetCheck check)
    {
        using var turn = UsageScope.Begin(host: "api", session: "s1", turn: 2, tags: Visitor);
        return await check.BeforeAsync(turn, CancellationToken.None);
    }

    /// <summary>
    /// Whatever total a budget reads, a stopped answer brings it to its limit, and the stop says what is known to be
    /// spent.
    /// </summary>
    [TestCase(BudgetFor.Everyone, BudgetScope.Session)]
    [TestCase(BudgetFor.Everyone, BudgetScope.Run)]
    [TestCase(BudgetFor.Everyone, BudgetScope.Day)]
    [TestCase(BudgetFor.Everyone, BudgetScope.Month)]
    [TestCase(BudgetFor.Visitors, BudgetScope.Day)]
    [TestCase(BudgetFor.Visitors, BudgetScope.Month)]
    [TestCase(BudgetFor.EachVisitor, BudgetScope.Day)]
    public async Task AStoppedAnswer_BringsABudgetToItsLimit(BudgetFor who, BudgetScope scope)
    {
        var (check, _) = await AfterAsync(new Budget("cap", who, scope, 0.10m, [], BudgetAction.Stop), most: 0.09m);

        var stop = (await NextAsync(check)).Stop;

        Assert.That((stop?.BudgetId, stop?.SpentUsd, stop?.LimitUsd), Is.EqualTo(("cap", 0.02m, 0.10m)));
    }

    /// <summary>Under the limit the request goes, warned at the threshold the stopped answer passed.</summary>
    [Test]
    public async Task AStoppedAnswer_PassesAWarning_SayingTheKnownCost()
    {
        var (check, _) = await AfterAsync(ChatCap, most: 0.05m);

        var verdict = await NextAsync(check);

        Assert.Multiple(() =>
        {
            Assert.That(verdict.Stop, Is.Null);
            Assert.That(verdict.Warnings, Is.EqualTo(new[] { new BudgetWarning("chat-cap", 0.5m, 0.02m, 0.10m, true) }));
        });
    }

    /// <summary>
    /// A stopped answer brings a chat to an ask budget's limit, and the owner's list still says the known cost.
    /// </summary>
    [Test]
    public async Task AnAskBudget_IsReachedByAStoppedAnswer_AndTheOwnerReadsTheKnownCost()
    {
        var askCap = ChatCap with { Action = BudgetAction.Ask };
        var (check, _) = await AfterAsync(askCap, most: 0.09m, new InMemoryBudgetAskStore());

        var stopping = await check.StoppingAskAsync("s1", Visitor, CancellationToken.None);
        decimal? spent = await check.SpentByAsync("chat-cap", "s1", Visitor);

        Assert.That((stopping?.Id, spent), Is.EqualTo(("chat-cap", 0.02m)));
    }

    /// <summary>
    /// The budgets page, the visitor's own day and a turn's closing usage all still say the known cost, with the
    /// stopped answer counted as a request without a price.
    /// </summary>
    [Test]
    public async Task NoFigureAPersonReads_HoldsTheBound()
    {
        var (_, ledger) = await AfterAsync(ChatCap, most: 0.09m);
        var today = DateOnly.FromDateTime(Now.UtcDateTime);

        var page = BudgetUse.Of(today, ledger.Records);
        var visitorsDay = BudgetUse.OfVisitor(today, ledger.Records, "v1", []);
        var closing = UsageReport.Total("turn", ledger.Records);

        var twoCents = new BudgetPeriodUse(0.02m, 0.02m);
        Assert.Multiple(() =>
        {
            Assert.That(page, Is.EqualTo(new BudgetUseReply(twoCents, twoCents, 0.02m, 1)));
            Assert.That(visitorsDay.SpentUsd, Is.EqualTo(0.02m));
            Assert.That((closing.Cost, closing.Unpriced, closing.Input, closing.Output),
                Is.EqualTo((0.02m, 1, 15_000L, 5_000L)));
        });
    }
}
