using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Tests.Usage.Sinks;

/// <summary>
/// The running total a budget reads (F7.2 step 1): each priced request added up by its session, run, task, visitor's
/// day, service and the day and month it fell in, seeded from the month's ledger and trimmed as the day and the month
/// turn.
/// </summary>
public class SpendTallyTests
{
    private static readonly DateTimeOffset Today = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly TodaysDate = DateOnly.FromDateTime(Today.UtcDateTime);

    private static UsageRecord Request(DateTimeOffset at, decimal? usd, string session = "s1", string? run = null,
        string? task = null, string? service = null, string? visitor = null, string? parent = null,
        string purpose = UsagePurpose.Turn) =>
        new(at, 1, purpose, "api", session, 1, task, run, service, "claude-haiku-5-5",
            new UsageTokens(10, null, null, 5, null), 1, "stop",
            usd is { } amount ? new UsageCost("USD", amount, "2026-11-01") : null, Parent: parent, Visitor: visitor);

    private static SpendTally TallyAt(DateTimeOffset now, out FakeTimeProvider clock)
    {
        clock = new FakeTimeProvider(now);
        return new SpendTally(new ListUsageSink(), clock, PriceTable.Empty);
    }

    /// <summary>A priced request counts toward every total it belongs to.</summary>
    [Test]
    public void APricedRequest_CountsTowardEachOfItsTotals()
    {
        var tally = TallyAt(Today, out _);

        tally.Record(Request(Today, 0.25m, session: "s1", run: "run-1", task: "fix:1", service: "open-door",
            visitor: "v1"));
        tally.Record(Request(Today, 0.10m, session: "s2"));

        Assert.Multiple(() =>
        {
            Assert.That(tally.Spent(SpendKey.OfSession("s1")), Is.EqualTo(0.25m));
            Assert.That(tally.Spent(SpendKey.OfSession("s2")), Is.EqualTo(0.10m));
            Assert.That(tally.Spent(SpendKey.OfRun("run-1")), Is.EqualTo(0.25m));
            Assert.That(tally.Spent(SpendKey.OfTask("fix:1")), Is.EqualTo(0.25m));
            Assert.That(tally.Spent(SpendKey.OfVisitor("v1", TodaysDate)), Is.EqualTo(0.25m));
            Assert.That(tally.Spent(SpendKey.OfServiceDay("open-door", TodaysDate)), Is.EqualTo(0.25m));
            Assert.That(tally.Spent(SpendKey.OfServiceMonth("open-door", TodaysDate)), Is.EqualTo(0.25m));
            Assert.That(tally.Spent(SpendKey.OfDay(TodaysDate)), Is.EqualTo(0.35m));
            Assert.That(tally.Spent(SpendKey.OfMonth(TodaysDate)), Is.EqualTo(0.35m));
            Assert.That(tally.Spent(SpendKey.OfSession("nobody")), Is.EqualTo(0m), "nothing spent is nothing");
        });
    }

    /// <summary>The total counts what the ledger stored, its price included, and hands that back.</summary>
    [Test]
    public void ARequest_IsCountedAsTheInnerSinkStoredIt()
    {
        var pricing = new PricedAt(0.40m);
        var tally = new SpendTally(pricing, new FakeTimeProvider(Today), PriceTable.Empty);

        var stored = tally.Record(Request(Today, usd: null));

        Assert.Multiple(() =>
        {
            Assert.That(stored.Cost?.Amount, Is.EqualTo(0.40m));
            Assert.That(tally.Spent(SpendKey.OfSession("s1")), Is.EqualTo(0.40m));
        });
    }

    /// <summary>
    /// A subagent's own request counts only for its own session; the roll-up its parent writes carries it to the rest,
    /// so a delegation is counted once.
    /// </summary>
    [Test]
    public void ASubagentsRequest_CountsForItsOwnSession_AndItsRollUpForTheRest()
    {
        var tally = TallyAt(Today, out _);

        tally.Record(Request(Today, 0.20m, session: "child", run: "run-1", visitor: "v1", parent: "s1#1"));
        tally.Record(Request(Today, 0.20m, session: "s1", run: "run-1", visitor: "v1",
            purpose: UsagePurpose.SubSession));

        Assert.Multiple(() =>
        {
            Assert.That(tally.Spent(SpendKey.OfSession("child")), Is.EqualTo(0.20m));
            Assert.That(tally.Spent(SpendKey.OfSession("s1")), Is.EqualTo(0.20m));
            Assert.That(tally.Spent(SpendKey.OfRun("run-1")), Is.EqualTo(0.20m));
            Assert.That(tally.Spent(SpendKey.OfVisitor("v1", TodaysDate)), Is.EqualTo(0.20m));
            Assert.That(tally.Spent(SpendKey.OfDay(TodaysDate)), Is.EqualTo(0.20m));
        });
    }

    /// <summary>A request nobody could price adds nothing: it's unknown, never counted as free or as a guess.</summary>
    [Test]
    public void AnUnpricedRequest_AddsNothing()
    {
        var tally = TallyAt(Today, out _);

        tally.Record(Request(Today, usd: null));

        Assert.That(tally.Spent(SpendKey.OfDay(TodaysDate)), Is.EqualTo(0m));
    }

    /// <summary>
    /// The month's ledger read at start-up counts for the month; a request of an earlier day counts for no day today.
    /// </summary>
    [Test]
    public void ASeededEarlierDay_CountsForTheMonth_NotForToday()
    {
        var tally = TallyAt(Today, out _);

        tally.Seed([Request(Today.AddDays(-3), 1.00m, visitor: "v1"), Request(Today, 0.50m)]);

        Assert.Multiple(() =>
        {
            Assert.That(tally.Spent(SpendKey.OfMonth(TodaysDate)), Is.EqualTo(1.50m));
            Assert.That(tally.Spent(SpendKey.OfDay(TodaysDate)), Is.EqualTo(0.50m));
            Assert.That(tally.Spent(SpendKey.OfSession("s1")), Is.EqualTo(1.50m));
            Assert.That(tally.Spent(SpendKey.OfVisitor("v1", TodaysDate)), Is.EqualTo(0m));
        });
    }

    /// <summary>When the day turns, yesterday's day totals are gone and the month's stay.</summary>
    [Test]
    public void WhenTheDayTurns_TheDaysTotalsStartAgain_AndTheMonthsStay()
    {
        var yesterday = Today.AddDays(-1);
        var tally = TallyAt(yesterday, out var clock);
        tally.Record(Request(yesterday, 0.30m, service: "open-door", visitor: "v1"));

        clock.SetUtcNow(Today);

        Assert.Multiple(() =>
        {
            Assert.That(tally.Spent(SpendKey.OfDay(TodaysDate)), Is.EqualTo(0m));
            Assert.That(tally.Spent(SpendKey.OfDay(TodaysDate.AddDays(-1))), Is.EqualTo(0m), "a past day is dropped");
            Assert.That(tally.Spent(SpendKey.OfServiceDay("open-door", TodaysDate.AddDays(-1))), Is.EqualTo(0m));
            Assert.That(tally.Spent(SpendKey.OfMonth(TodaysDate)), Is.EqualTo(0.30m));
            Assert.That(tally.Spent(SpendKey.OfSession("s1")), Is.EqualTo(0.30m));
        });
    }

    /// <summary>When the month turns, every total starts again, as the month's ledger read at start-up would.</summary>
    [Test]
    public void WhenTheMonthTurns_EveryTotalStartsAgain()
    {
        var lastOfOctober = new DateTimeOffset(2026, 10, 31, 23, 0, 0, TimeSpan.Zero);
        var tally = TallyAt(lastOfOctober, out var clock);
        tally.Record(Request(lastOfOctober, 0.30m, run: "run-1"));

        clock.SetUtcNow(lastOfOctober.AddHours(2));
        var november = new DateOnly(2026, 11, 1);

        Assert.Multiple(() =>
        {
            Assert.That(tally.Spent(SpendKey.OfMonth(november)), Is.EqualTo(0m));
            Assert.That(tally.Spent(SpendKey.OfSession("s1")), Is.EqualTo(0m));
            Assert.That(tally.Spent(SpendKey.OfRun("run-1")), Is.EqualTo(0m));
        });
    }

    /// <summary>A sink that prices each request at one amount, as the pricing sink does from its table.</summary>
    private sealed class PricedAt(decimal usd) : IUsageSink
    {
        public UsageRecord Record(UsageRecord record) =>
            record with { Cost = new UsageCost("USD", usd, "2026-11-01") };
    }
}
