using LouisAgent.Core.Logging;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Tests.Usage.Sinks;

/// <summary>
/// What counts toward a limit: every known cost, and an answer that ended early at the most it can have cost, a
/// subagent's too. What was spent stays the known cost alone.
/// </summary>
public class SpendTowardLimitTests
{
    private static readonly DateTimeOffset Today = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly TodaysDate = DateOnly.FromDateTime(Today.UtcDateTime);

    /// <summary>The day after, which is the first of the next month.</summary>
    private static readonly DateTimeOffset NextMonth = Today.AddDays(1);

    private static readonly DateOnly FirstOfNextMonth = DateOnly.FromDateTime(NextMonth.UtcDateTime);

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

    /// <summary>Who the visitor's chat works for, as each of its own lines says.</summary>
    private static readonly UsageTags Visitors = new("fix:1", "run-1", "open-door", Visitor: "v1");

    /// <summary>Every total the visitor's chat belongs to.</summary>
    private static readonly SpendKey[] ChatsTotals =
    [
        SpendKey.OfSession("chat"), SpendKey.OfRun("run-1"), SpendKey.OfTask("fix:1"),
        SpendKey.OfVisitor("v1", TodaysDate), SpendKey.OfServiceDay("open-door", TodaysDate),
        SpendKey.OfServiceMonth("open-door", TodaysDate), SpendKey.OfDay(TodaysDate), SpendKey.OfMonth(TodaysDate),
    ];

    /// <summary>The total over a ledger that keeps nothing, at the test's time.</summary>
    private static SpendTally Tally(FakeTimeProvider? clock = null) =>
        new(new ListUsageSink(), clock ?? new FakeTimeProvider(Today), Prices);

    /// <summary>A finished request of known cost.</summary>
    private static UsageRecord Finished(decimal usd, string session = "chat", UsageTags? tags = null, int turn = 1) =>
        new(Today, 1, UsagePurpose.Turn, "api", session, turn, (tags ?? Visitors).Task, (tags ?? Visitors).Run,
            (tags ?? Visitors).Service, "claude-haiku-5-5", new UsageTokens(10, null, null, 5, null), 1, "stop",
            new UsageCost("USD", usd, "2026-11-01"), (tags ?? Visitors).Parent, Visitor: (tags ?? Visitors).Visitor);

    /// <summary>A stopped request, its cost unknown, that can have cost this much at the most.</summary>
    private static UsageRecord Stopped(decimal most, string session = "chat", UsageTags? tags = null) =>
        Finished(0m, session, tags) with
        {
            Tokens = new UsageTokens(null, null, null, null, null),
            Stop = "cancelled",
            Cost = null,
            Most = new UsageTokens((long)(most * 1_000_000m) - 100_000, null, null, 100_000, null),
        };

    /// <summary>The row a chat writes for what a subagent it asked used.</summary>
    private static UsageRecord RollUp(decimal? usd, string session = "chat", UsageTags? tags = null, int turn = 1) =>
        Finished(usd ?? 0m, session, tags, turn) with
        {
            Purpose = UsagePurpose.SubSession,
            Model = "agent:helper",
            Cost = usd is { } known ? new UsageCost("USD", known, null) : null,
        };

    /// <summary>The tags of a subagent this chat asked: its parent, and no visitor of its own.</summary>
    private static UsageTags AskedBy(string session) => new(null, "run-1", "open-door", Parent: $"{session}#1");

    /// <summary>What each of the chat's totals holds, by one reading.</summary>
    private static decimal[] EachTotal(Func<SpendKey, decimal> reading) => [.. ChatsTotals.Select(reading)];

    /// <summary>This amount in every one of the chat's totals.</summary>
    private static decimal[] InEach(decimal usd) => [.. ChatsTotals.Select(_ => usd)];

    /// <summary>
    /// A stopped answer counts once, at its highest price, toward each total it belongs to, live and read back alike;
    /// what is known to be spent doesn't move.
    /// </summary>
    [TestCase(false, TestName = "AStoppedAnswer_CountsAtItsHighestPrice_Live")]
    [TestCase(true, TestName = "AStoppedAnswer_CountsAtItsHighestPrice_ReadBack")]
    public void AStoppedAnswer_CountsAtItsHighestPrice(bool readBack)
    {
        var tally = Tally();
        UsageRecord[] lines = [Finished(0.25m), Stopped(0.50m)];

        if (readBack) tally.Seed(lines);
        else
            foreach (var line in lines)
                tally.Record(line);

        Assert.Multiple(() =>
        {
            Assert.That(EachTotal(tally.TowardLimit), Is.EqualTo(InEach(0.75m)));
            Assert.That(EachTotal(tally.Spent), Is.EqualTo(InEach(0.25m)), "the known cost alone");
        });
    }

    /// <summary>An answer whose cost is known counts that, once, whatever else its line says.</summary>
    [Test]
    public void AnAnswerWhoseUsageCame_CountsItsCost_AndNoBoundBesideIt()
    {
        var tally = Tally();

        tally.Record(Finished(0.25m) with { Most = Stopped(0.50m).Most });

        Assert.That(EachTotal(tally.TowardLimit), Is.EqualTo(InEach(0.25m)));
    }

    /// <summary>
    /// A delegation counts once: the subagent's cost reaches the chat's totals as it is spent, and the roll-up that
    /// follows adds nothing more.
    /// </summary>
    [Test]
    public void ADelegation_CountsAsItIsSpent_AndOnce()
    {
        var tally = Tally();
        tally.Record(Finished(0.10m));

        tally.Record(Finished(0.20m, "child", AskedBy("chat")));
        decimal[] during = EachTotal(tally.TowardLimit);
        tally.Record(RollUp(0.20m));

        Assert.Multiple(() =>
        {
            Assert.That(during, Is.EqualTo(InEach(0.30m)), "before the roll-up is written");
            Assert.That(EachTotal(tally.TowardLimit), Is.EqualTo(InEach(0.30m)), "and after it");
            Assert.That(tally.TowardLimit(SpendKey.OfSession("child")), Is.EqualTo(0.20m));
            Assert.That(EachTotal(tally.Spent), Is.EqualTo(InEach(0.30m)));
        });
    }

    /// <summary>
    /// A subagent stopped before it answered leaves no roll-up, and still reaches every total of the chat that asked
    /// it: what it had finished at its cost, and what was cut off at its highest price.
    /// </summary>
    [TestCase(false, TestName = "AStoppedSubagent_ReachesItsChatsTotals_Live")]
    [TestCase(true, TestName = "AStoppedSubagent_ReachesItsChatsTotals_ReadBack")]
    public void AStoppedSubagent_ReachesItsChatsTotals(bool readBack)
    {
        var tally = Tally();
        UsageRecord[] lines =
        [
            Finished(0.10m), Finished(0.20m, "child", AskedBy("chat")), Stopped(0.50m, "child", AskedBy("chat")),
        ];

        if (readBack) tally.Seed(lines);
        else
            foreach (var line in lines)
                tally.Record(line);

        Assert.Multiple(() =>
        {
            Assert.That(EachTotal(tally.TowardLimit), Is.EqualTo(InEach(0.80m)));
            Assert.That(tally.TowardLimit(SpendKey.OfSession("child")), Is.EqualTo(0.70m));
            Assert.That(EachTotal(tally.Spent), Is.EqualTo(InEach(0.10m)));
        });
    }

    /// <summary>
    /// A subagent whose answer broke off reports back with what it knows, so its roll-up and its own lines both come:
    /// each part still counts once.
    /// </summary>
    [Test]
    public void ASubagentThatFailedAndReported_CountsEachPartOnce()
    {
        var tally = Tally();
        tally.Seed([
            Finished(0.10m), Finished(0.20m, "child", AskedBy("chat")), Stopped(0.50m, "child", AskedBy("chat")),
            RollUp(0.20m),
        ]);

        Assert.That(EachTotal(tally.TowardLimit), Is.EqualTo(InEach(0.80m)));
    }

    /// <summary>A subagent's own subagent reaches the chat at the top as well, once, stopped or finished.</summary>
    [Test]
    public void ASubagentsSubagent_ReachesTheChatAtTheTop_Once()
    {
        var tally = Tally();
        tally.Seed([
            Finished(0.01m), Finished(0.02m, "child", AskedBy("chat")),
            Finished(0.04m, "grandchild", AskedBy("child")), RollUp(0.04m, "child", AskedBy("chat")),
            Stopped(0.50m, "grandchild-2", AskedBy("child")), RollUp(0.06m),
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(EachTotal(tally.TowardLimit), Is.EqualTo(InEach(0.57m)));
            Assert.That(tally.TowardLimit(SpendKey.OfSession("child")), Is.EqualTo(0.56m));
            Assert.That(EachTotal(tally.Spent), Is.EqualTo(InEach(0.07m)));
        });
    }

    /// <summary>A subagent on another instance is seen only in its roll-up, which then counts whole.</summary>
    [Test]
    public void ASubagentOnAnotherInstance_CountsThroughItsRollUp()
    {
        var tally = Tally();

        tally.Seed([Finished(0.10m), Finished(0.20m, "child", AskedBy("chat")), RollUp(0.20m), RollUp(0.40m)]);

        Assert.That(EachTotal(tally.TowardLimit), Is.EqualTo(InEach(0.70m)));
    }

    /// <summary>
    /// A subagent of a chat this instance doesn't have counts its known costs for itself alone, since that chat's own
    /// roll-up has them; a stopped answer is in nobody's roll-up, so it counts toward each total it names.
    /// </summary>
    [Test]
    public void ASubagentOfAChatNotHere_CountsOnlyItsStoppedAnswersBeyondItself()
    {
        var tally = Tally();

        tally.Seed([Finished(0.20m, "child", AskedBy("away")), Stopped(0.50m, "child", AskedBy("away"))]);

        Assert.Multiple(() =>
        {
            Assert.That(tally.TowardLimit(SpendKey.OfSession("child")), Is.EqualTo(0.70m));
            Assert.That(tally.TowardLimit(SpendKey.OfDay(TodaysDate)), Is.EqualTo(0.50m));
            Assert.That(tally.TowardLimit(SpendKey.OfServiceDay("open-door", TodaysDate)), Is.EqualTo(0.50m));
        });
    }

    /// <summary>When the day turns a stopped answer leaves the day's totals and stays in the month's.</summary>
    [Test]
    public void WhenTheDayTurns_AStoppedAnswerStaysInTheMonthAlone()
    {
        var clock = new FakeTimeProvider(Today.AddDays(-1));
        var tally = Tally(clock);
        tally.Record(Stopped(0.50m) with { At = Today.AddDays(-1) });

        clock.SetUtcNow(Today);

        Assert.Multiple(() =>
        {
            Assert.That(tally.TowardLimit(SpendKey.OfDay(TodaysDate)), Is.EqualTo(0m));
            Assert.That(tally.TowardLimit(SpendKey.OfDay(TodaysDate.AddDays(-1))), Is.EqualTo(0m));
            Assert.That(tally.TowardLimit(SpendKey.OfMonth(TodaysDate)), Is.EqualTo(0.50m));
        });
    }

    /// <summary>When the month turns, what counts toward a limit starts again too.</summary>
    [Test]
    public void WhenTheMonthTurns_AStoppedAnswerIsGone()
    {
        var clock = new FakeTimeProvider(Today);
        var tally = Tally(clock);
        tally.Record(Stopped(0.50m));
        decimal before = tally.TowardLimit(SpendKey.OfSession("chat"));

        clock.SetUtcNow(Today.AddDays(1));

        Assert.That((before, tally.TowardLimit(SpendKey.OfSession("chat"))), Is.EqualTo((0.50m, 0m)));
    }

    /// <summary>
    /// A chat open as the month turns is still the one that asked, so its stopped subagent reaches each of its totals
    /// in the new month.
    /// </summary>
    [Test]
    public void AsTheMonthTurns_AStoppedSubagentStillReachesItsChat()
    {
        var clock = new FakeTimeProvider(Today);
        var tally = Tally(clock);
        tally.Record(Finished(0.10m));
        clock.SetUtcNow(NextMonth);

        tally.Record(Stopped(0.50m, "child", AskedBy("chat")) with { At = NextMonth });

        Assert.Multiple(() =>
        {
            Assert.That(tally.TowardLimit(SpendKey.OfSession("chat")), Is.EqualTo(0.50m));
            Assert.That(tally.TowardLimit(SpendKey.OfTask("fix:1")), Is.EqualTo(0.50m));
            Assert.That(tally.TowardLimit(SpendKey.OfMonth(FirstOfNextMonth)), Is.EqualTo(0.50m));
        });
    }

    /// <summary>
    /// What a chat was counted for in the month before is no part of the new one, so a roll-up written after the turn
    /// counts for all this month hasn't counted yet.
    /// </summary>
    [Test]
    public void AsTheMonthTurns_WhatWasCountedStartsAgain()
    {
        var clock = new FakeTimeProvider(Today);
        var tally = Tally(clock);
        tally.Seed([Finished(0.10m), Finished(0.20m, "child", AskedBy("chat"))]);
        clock.SetUtcNow(NextMonth);

        tally.Record(Finished(0.05m, "child", AskedBy("chat")) with { At = NextMonth });
        decimal during = tally.TowardLimit(SpendKey.OfSession("chat"));
        tally.Record(RollUp(0.25m) with { At = NextMonth });

        Assert.That((during, tally.TowardLimit(SpendKey.OfSession("chat"))), Is.EqualTo((0.05m, 0.25m)));
    }

    /// <summary>A chat with no line in the month that ended is let go, so what is kept never grows for ever.</summary>
    [Test]
    public void AsTheMonthTurns_AChatSilentForAWholeMonthIsLetGo()
    {
        var clock = new FakeTimeProvider(Today.AddMonths(-1));
        var tally = Tally(clock);
        tally.Record(Finished(0.10m) with { At = Today.AddMonths(-1) });
        clock.SetUtcNow(Today);
        tally.Record(Finished(0.10m, "other"));
        clock.SetUtcNow(NextMonth);

        tally.Record(Stopped(0.50m, "child", AskedBy("chat")) with { At = NextMonth });
        tally.Record(Stopped(0.30m, "child-2", AskedBy("other")) with { At = NextMonth });

        Assert.Multiple(() =>
        {
            Assert.That(tally.TowardLimit(SpendKey.OfSession("chat")), Is.EqualTo(0m), "silent since October");
            Assert.That(tally.TowardLimit(SpendKey.OfSession("other")), Is.EqualTo(0.30m), "heard in November");
        });
    }

    /// <summary>
    /// A model with no price adds nothing, stopped or finished, and the log says so once; an answer that ended early
    /// on a model that has one is never said to have none, nor is the roll-up of a subagent it happened to.
    /// </summary>
    [Test]
    public void OnlyAModelWithNoPrice_IsSaidToHaveNone_AndOnce()
    {
        var tally = Tally();
        var neverSent = Stopped(0.50m) with { Most = null };
        UsageRecord[] priced = [Stopped(0.50m), neverSent, RollUp(usd: null)];
        UsageRecord[] unpriced =
        [
            Stopped(0.50m, "other") with { Model = "free-model" },
            Finished(0m, "other") with
            {
                Model = "free-model",
                Cost = null,
            },
        ];

        string log = LogOf(() => tally.Seed([.. priced, .. unpriced]));

        Assert.Multiple(() =>
        {
            Assert.That(log.Split("has no price"), Has.Length.EqualTo(2), "said once: " + log);
            Assert.That(log, Does.Contain("free-model has no price"));
            Assert.That(tally.TowardLimit(SpendKey.OfSession("other")), Is.EqualTo(0m));
        });
    }

    /// <summary>What the console shows while something runs.</summary>
    private static string LogOf(Action runs)
    {
        var original = Console.Error;
        using var stderr = new StringWriter();
        Console.SetError(stderr);
        try
        {
            AgentLogging.Configure(null);
            runs();
        }
        finally
        {
            Console.SetError(original);
            AgentLogging.Configure(null);
        }

        return stderr.ToString();
    }
}
