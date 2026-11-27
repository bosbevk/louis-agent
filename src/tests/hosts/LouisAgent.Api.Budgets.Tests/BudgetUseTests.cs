using LouisAgent.Api.Contracts.Budgets.Replies;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Api.Budgets.Tests;

/// <summary>
/// What has been spent, from a ledger across two days, two months and two visitors: today and the month by everyone
/// and by the visitors, the most one visitor spent today, and the requests nobody priced, counted apart.
/// </summary>
public class BudgetUseTests
{
    private static readonly DateOnly Today = new(2026, 11, 27);
    private static readonly DateTimeOffset Noon = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Today: an admin's request ($1.00), visitor A twice ($0.30, $0.20), visitor B ($0.40) and B again unpriced;
    /// yesterday visitor A ($0.10); last month a big one ($5.00) that no longer counts.
    /// </summary>
    private static readonly IReadOnlyList<UsageRecord> Ledger =
    [
        Request(Noon, 1.00m),
        Visitors(Noon, "visitor-a", 0.30m),
        Visitors(Noon.AddHours(1), "visitor-a", 0.20m),
        Visitors(Noon, "visitor-b", 0.40m),
        Visitors(Noon, "visitor-b", null),
        Visitors(Noon.AddDays(-1), "visitor-a", 0.10m),
        Request(Noon.AddMonths(-1), 5.00m)
    ];

    /// <summary>Today and the month, by everyone and by the visitors.</summary>
    [Test]
    public void TheDayAndTheMonth_AreAddedUp_ByEveryoneAndByTheVisitors()
    {
        var use = BudgetUse.Of(Today, Ledger);

        Assert.Multiple(() =>
        {
            Assert.That(use.Today, Is.EqualTo(new BudgetPeriodUse(1.90m, 0.90m)));
            Assert.That(use.Month, Is.EqualTo(new BudgetPeriodUse(2.00m, 1.00m)));
        });
    }

    /// <summary>The most one visitor spent today is visitor A's two requests, not B's one.</summary>
    [Test]
    public void TheMostOneVisitorSpentToday_IsTheirRequestsAddedUp() =>
        Assert.That(BudgetUse.Of(Today, Ledger).MostByOneVisitorToday, Is.EqualTo(0.50m));

    /// <summary>A request nobody priced is counted apart, not as free.</summary>
    [Test]
    public void AnUnpricedRequest_IsCountedApart() => Assert.That(BudgetUse.Of(Today, Ledger).Unpriced, Is.EqualTo(1));

    /// <summary>With nothing priced, what was spent is unknown, never 0.</summary>
    [Test]
    public void NothingPriced_IsUnknown_NotNothing()
    {
        var use = BudgetUse.Of(Today, [Visitors(Noon, "visitor-a", null)]);

        Assert.That(use, Is.EqualTo(new BudgetUseReply(new BudgetPeriodUse(null, null),
            new BudgetPeriodUse(null, null), null, 1)));
    }

    /// <summary>A request of the host's own, an admin's or an eval's, at the time given.</summary>
    private static UsageRecord Request(DateTimeOffset at, decimal? usd) => new(at, 1, UsagePurpose.Turn, "api",
        "sess_admin", 1, null, null, null, "claude-sonnet-5-5", new UsageTokens(10, 0, 0, 10, null), 1_000, "stop",
        usd is { } amount ? new UsageCost("USD", amount, "2026-11-01") : null);

    /// <summary>A visitor's request, tagged by the open door and by their day's tag.</summary>
    private static UsageRecord Visitors(DateTimeOffset at, string visitor, decimal? usd) =>
        Request(at, usd) with { Service = OpenDoor.LedgerService, Visitor = visitor };
}
