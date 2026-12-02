using LouisAgent.Abstractions.Logging;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Usage.Messages;
using LouisAgent.Core.Usage.Messages.Holes;
using LouisAgent.Core.Usage.Periods;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Usage.Sinks;

/// <summary>
/// Keeps a running total of what has been spent, so a budget can ask "how much so far?" before every request without
/// reading the ledger. Each request is added as the ledger stores it, to its session, its run, its task, its visitor's
/// day, its service's day and month, and to the day and the month. At start-up it is handed the month already written,
/// so a restart forgets nothing. Amounts are in the price table's currency, US dollars.
/// </summary>
/// <remarks>
/// <para>
/// Materialized View, kept by a Decorator on the ledger's sink: a read model built as the data is written, from the
/// one place every priced request passes. Louis's pick (F7.2), over reading the ledger before every check (a few
/// megabytes, over the file share on Azure, hundreds of times a run) and over a read kept for 30 seconds (a fast tool
/// loop spending unseen). It is exact in one process, which is what Azure runs per site; another process writing the
/// same ledger is seen after a restart.
/// </para>
/// <para>
/// A request nobody could price adds nothing and is logged once per model (Louis's pick: never guessed, never 0 on
/// the page). A request made inside a subagent counts only for its own session: its parent's roll-up row carries
/// it to every other total, so a delegation is counted once (Louis's pick), on this instance or another.
/// </para>
/// </remarks>
/// <param name="inner">The sink that prices and stores each record.</param>
/// <param name="clock">What today is, in UTC.</param>
/// <seealso href="https://learn.microsoft.com/en-us/azure/architecture/patterns/materialized-view">Microsoft: the Materialized View pattern</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0007-measure-every-request.md">ADR 0007: measure every request</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0046-dates-are-utc.md">ADR 0046: dates are UTC</seealso>
public sealed class SpendTally(IUsageSink inner, TimeProvider clock) : IUsageSink
{
    private static readonly ILogger Log = AgentLogging.For<SpendTally>();

    private readonly Lock _gate = new();
    private readonly Dictionary<SpendKey, decimal> _spent = [];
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

    /// <summary>What has been spent toward a total so far; nothing spent is 0.</summary>
    public decimal Spent(SpendKey key)
    {
        lock (_gate)
        {
            TurnTheDay();
            return _spent.GetValueOrDefault(key);
        }
    }

    /// <summary>Adds a priced record to each total it belongs to, or says once that its model has no price.</summary>
    private void Add(UsageRecord record)
    {
        if (record.Cost is not { } cost)
        {
            SayNotPriced(record.Model);
            return;
        }

        lock (_gate)
        {
            TurnTheDay();
            foreach (var key in KeysOf(record)) _spent[key] = _spent.GetValueOrDefault(key) + cost.Amount;
        }
    }

    /// <summary>
    /// The totals a record counts toward: none outside this month; a subagent's own request its session's alone;
    /// otherwise its month's, and its day's when it fell today.
    /// </summary>
    private IEnumerable<SpendKey> KeysOf(UsageRecord record)
    {
        if (!UsagePeriod.MonthOf(_today).Holds(record.At)) yield break;
        if (record.Session is { } session) yield return SpendKey.OfSession(session);
        // A subagent's request was rolled up into its parent's row, which counts for everything else.
        if (record.IsRolledUpByItsParent) yield break;

        var day = DateOnly.FromDateTime(record.At.UtcDateTime);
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

        if (UsagePeriod.MonthOf(today) != UsagePeriod.MonthOf(_today))
            _spent.Clear();
        else
            foreach (var pastDay in _spent.Keys.Where(key => key.IsOfADay).ToList())
                _spent.Remove(pastDay);
        _today = today;
    }

    /// <summary>Logs once per model that its requests have no price, so the log says why a total looks low.</summary>
    private void SayNotPriced(string? model)
    {
        string named = model ?? "(no model)";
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
