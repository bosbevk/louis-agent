using LouisAgent.Abstractions.Logging;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Pricing.Highest;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Messages;
using LouisAgent.Core.Usage.Messages.Holes;
using LouisAgent.Core.Usage.Periods;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks.Totals;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Usage.Sinks;

/// <summary>
/// Keeps running totals of the ledger, so a budget can ask before every request without reading the file: what is known
/// to be spent, and what counts toward a limit. Amounts are in the price table's currency, US dollars.
/// </summary>
/// <remarks>
/// Materialized View, kept by a Decorator on the ledger's sink: a read model built as the data is written, from the
/// one place every priced request passes, so a check before each request is a lookup and never a read of the file. It
/// is exact in one process; another process writing the same ledger is seen after a restart.
/// </remarks>
/// <param name="inner">The sink that prices and stores each record.</param>
/// <param name="clock">What today is, in UTC.</param>
/// <param name="prices">
/// What an answer that ended early is priced by toward a limit; with none, only known costs count.
/// </param>
/// <seealso href="https://learn.microsoft.com/en-us/azure/architecture/patterns/materialized-view">Microsoft: the Materialized View pattern</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0007-measure-every-request.md">ADR 0007: measure every request</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0046-dates-are-utc.md">ADR 0046: dates are UTC</seealso>
public sealed class SpendTally(IUsageSink inner, TimeProvider clock, PriceTable? prices = null) : IUsageSink
{
    private static readonly ILogger Log = AgentLogging.For<SpendTally>();

    private readonly PriceTable _prices = prices ?? PriceTable.Empty;
    private readonly Lock _gate = new();
    private readonly RunningTotals _spent = new();
    private readonly RunningTotals _towardLimit = new();
    private readonly AskingChats _asking = new();
    private readonly HashSet<string> _unpricedModels = [];
    private DateOnly _today = TodayOf(clock);

    /// <summary>The sink that prices and stores each record.</summary>
    public IUsageSink Inner => inner;

    /// <summary>Stores the record, then counts it as it was stored, its price included.</summary>
    public UsageRecord Record(UsageRecord record)
    {
        var stored = inner.Record(record);
        Add(stored);
        return stored;
    }

    /// <summary>Counts what the ledger already holds, read when the host starts.</summary>
    public void Seed(IEnumerable<UsageRecord> records)
    {
        foreach (var record in records) Add(record);
    }

    /// <summary>What is known to be spent toward a total so far; nothing spent is 0.</summary>
    public decimal Spent(SpendKey key) => Read(_spent, key);

    /// <summary>
    /// What counts toward a total's limit so far: what is known to be spent, and each answer that ended early at the
    /// most it can have cost. It is for holding a limit, never for showing as a cost.
    /// </summary>
    public decimal TowardLimit(SpendKey key) => Read(_towardLimit, key);

    /// <summary>One of the totals, as it stands today.</summary>
    private decimal Read(RunningTotals totals, SpendKey key)
    {
        lock (_gate)
        {
            TurnTheDay();
            return totals.Of(key);
        }
    }

    /// <summary>
    /// Adds a record to the totals it belongs to, by its cost or its highest price; one with neither adds nothing.
    /// </summary>
    private void Add(UsageRecord record)
    {
        decimal? highest = record.Cost is null ? HighestPrice.For(record, _prices) : null;
        if (record.Cost is null && highest is null)
        {
            SayWhenNotPriced(record);
            return;
        }

        lock (_gate)
        {
            TurnTheDay();
            if (!UsagePeriod.MonthOf(_today).Holds(record.At)) return;

            if (record.Cost is { } cost)
            {
                // A subagent's request was rolled up into its parent's row, which counts for everything else.
                _spent.Add(cost.Amount, KeysOf(record, record.At, beyondItsSession: !record.IsRolledUpByItsParent));
                AddTowardLimit(record, cost.Amount);
            }
            else if (highest is { } most)
                // It is in nobody's roll-up, so every total it or a chat above it names counts it now.
                _towardLimit.Add(most, KeysOf(_asking.ChainOf(record), record.At, beyondTheirSessions: true));
        }
    }

    /// <summary>
    /// Counts a known cost toward the limits of its own chat and of each one above it as it is spent, so a subagent
    /// that is stopped before its roll-up is written still counts, and one that finishes counts once.
    /// </summary>
    private void AddTowardLimit(UsageRecord record, decimal cost)
    {
        var chain = _asking.ChainOf(record);
        decimal counts = record.IsARollUp ? _asking.TakeUncounted(record, cost) : cost;
        _asking.CountFor(chain.Skip(1), counts);

        // Asked for by a chat that isn't here: that chat's own roll-up carries the cost to the wider totals.
        bool wholeChain = !chain[^1].IsRolledUpByItsParent;
        _towardLimit.Add(counts, KeysOf(chain, record.At, beyondTheirSessions: wholeChain));
    }

    /// <summary>The totals these chats belong to at that time, each once, however many of them share it.</summary>
    private IEnumerable<SpendKey> KeysOf(IEnumerable<UsageRecord> chain, DateTimeOffset at, bool beyondTheirSessions) =>
        chain.SelectMany(chat => KeysOf(chat, at, beyondTheirSessions)).Distinct();

    /// <summary>
    /// The totals a chat's record belongs to at a time of this month: its session's, and beyond it the month's and
    /// whatever its tags name, with the day's when the time is today.
    /// </summary>
    private IEnumerable<SpendKey> KeysOf(UsageRecord record, DateTimeOffset at, bool beyondItsSession)
    {
        if (record.Session is { } session) yield return SpendKey.OfSession(session);
        if (!beyondItsSession) yield break;

        var day = DateOnly.FromDateTime(at.UtcDateTime);
        yield return SpendKey.OfMonth(day);
        if (record.Run is { } run) yield return SpendKey.OfRun(run);
        if (record.Task is { } task) yield return SpendKey.OfTask(task);
        if (record.Service is { } monthService) yield return SpendKey.OfServiceMonth(monthService, day);
        if (day != _today) yield break;

        yield return SpendKey.OfDay(day);
        if (record.Service is { } dayService) yield return SpendKey.OfServiceDay(dayService, day);
        if (record.Visitor is { } visitor) yield return SpendKey.OfVisitor(visitor, day);
    }

    /// <summary>
    /// When the day has turned since the last look, drops the days before; when the month has, everything, as the
    /// month's ledger read at start-up would hold nothing of the month before.
    /// </summary>
    private void TurnTheDay()
    {
        var today = TodayOf(clock);
        if (today == _today) return;

        if (UsagePeriod.MonthOf(today) == UsagePeriod.MonthOf(_today))
        {
            _spent.ForgetDays();
            _towardLimit.ForgetDays();
        }
        else
        {
            _spent.Clear();
            _towardLimit.Clear();
            _asking.Clear();
        }

        _today = today;
    }

    /// <summary>Logs once per model that its requests have no price, so the log says why a total looks low.</summary>
    private void SayWhenNotPriced(UsageRecord record)
    {
        // A roll-up names a subagent and no model, and the subagent's own lines say what had no price.
        if (record.IsARollUp || _prices.Find(record.Model) is not null) return;

        string named = record.Model ?? "(no model)";
        lock (_gate)
        {
            if (!_unpricedModels.Add(named)) return;
        }

        var notPriced = new RequestNotPricedHoles(named);
        Log.Log(LogLevel.Warning, UsageLogMessage.RequestNotPriced, notPriced);
    }

    /// <summary>Today's UTC date by the clock.</summary>
    private static DateOnly TodayOf(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
}
