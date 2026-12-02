using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Messages;
using LouisAgent.Core.Usage.Messages.Holes;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Core.Usage.Reports;

/// <summary>
/// Reads a usage ledger back and adds it up: what each piece of work used and cost, with the records written before
/// they carried a price priced now.
/// </summary>
public static class UsageReport
{
    /// <summary>
    /// The month's ledger in a host's log folder, the month the day falls in, as the sink named its file; none without
    /// a folder or a file, so a host that keeps no ledger reads an empty month.
    /// </summary>
    /// <param name="folder">The host's log folder, where the ledger is written; none for a host that keeps none.</param>
    /// <param name="day">Any day of the month to read.</param>
    /// <param name="skipped">Hears of each line that isn't a record, which is then left out; none throws on it.</param>
    public static IReadOnlyList<UsageRecord> ReadMonth(string? folder, DateOnly day,
        Action<NotAUsageRecordHoles>? skipped = null)
    {
        if (folder is null) return [];
        var month = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        string path = Path.Combine(folder, JsonlUsageSink.FileNameFor(month));
        return File.Exists(path) ? [.. Read(path, skipped)] : [];
    }

    /// <summary>
    /// The records in a ledger file, one per JSON line. A line that isn't a record throws, naming its number, unless
    /// someone asked to hear of it instead, as the running total does at start-up, where one line a crash cut short
    /// mustn't stop the host.
    /// </summary>
    /// <param name="path">The ledger file.</param>
    /// <param name="skipped">Hears of each line that isn't a record, which is then left out; none throws on it.</param>
    public static IEnumerable<UsageRecord> Read(string path, Action<NotAUsageRecordHoles>? skipped = null)
    {
        int number = 0;
        foreach (string line in File.ReadLines(path))
        {
            number++;
            if (string.IsNullOrWhiteSpace(line)) continue;

            UsageRecord? record;
            try
            {
                record = JsonSerializer.Deserialize<UsageRecord>(line, JsonlUsageSink.Json);
            }
            catch (JsonException ex)
            {
                var notARecord = new NotAUsageRecordHoles(path, number, ex.Message);
                if (skipped is null)
                    throw new InvalidDataException(MessageText.Format(UsageErrorMessage.NotAUsageRecord, notARecord),
                        ex);
                skipped(notARecord);
                continue;
            }

            if (record is not null) yield return record;
        }
    }

    /// <summary>
    /// Records without a cost priced from <paramref name="prices"/>; records that have one keep it, since a stored cost
    /// is what the request was charged at.
    /// </summary>
    public static IEnumerable<UsageRecord> Price(IEnumerable<UsageRecord> records, PriceTable prices) =>
        records.Select(r => r.Cost is null ? r with { Cost = CostCalculator.For(r, prices) } : r);

    /// <summary>One total per key, in the order the keys first appear.</summary>
    public static IReadOnlyList<UsageTotal> Totals(IEnumerable<UsageRecord> records, Func<UsageRecord, string> keyOf) =>
        records.GroupBy(keyOf).Select(group => Total(group.Key, group)).ToList();

    /// <summary>
    /// The total of all <paramref name="records"/>. A sub-session's roll-up counts as the requests it stands for
    /// (<see cref="UsageRecord.Requests"/>), so a turn that delegated says how many requests were really made.
    /// </summary>
    public static UsageTotal Total(string key, IEnumerable<UsageRecord> records)
    {
        var list = records.ToList();
        var priced = list.Where(r => r.Cost is not null).ToList();
        return new UsageTotal(
            key,
            list.Sum(Requests),
            list.Sum(r => r.Tokens.Input ?? 0),
            list.Sum(r => r.Tokens.CacheWrite ?? 0),
            list.Sum(r => r.Tokens.CacheRead ?? 0),
            list.Sum(r => r.Tokens.Output ?? 0),
            priced.Count == 0 ? null : priced.Sum(r => r.Cost!.Amount),
            list.Where(r => r.Cost is null).Sum(Requests));
    }

    /// <summary>The model requests a record stands for: one, or a roll-up's count.</summary>
    private static int Requests(UsageRecord record) => record.Requests ?? 1;

    /// <summary>
    /// Adds totals up, e.g. the usage louis-agent reports for each reply of a fix (F3): requests and tokens add, and
    /// the cost is null only when none of them has one, as in <see cref="Total"/>.
    /// </summary>
    public static UsageTotal Sum(string key, IEnumerable<UsageTotal> totals)
    {
        var list = totals.ToList();
        var priced = list.Where(t => t.Cost is not null).ToList();
        return new UsageTotal(
            key,
            list.Sum(t => t.Requests),
            list.Sum(t => t.Input),
            list.Sum(t => t.CacheWrite),
            list.Sum(t => t.CacheRead),
            list.Sum(t => t.Output),
            priced.Count == 0 ? null : priced.Sum(t => t.Cost!.Value),
            list.Sum(t => t.Unpriced));
    }

    /// <summary>
    /// The piece of work a record belongs to: its task (e.g. <c>fix:e8b0b572223d</c>), else its triage or chat session.
    /// </summary>
    /// <remarks>A switch on the record's shape, one arm per case, read top to bottom like a table (ADR 0051).</remarks>
    public static string WorkOf(UsageRecord record) => record switch
    {
        { Task: { } task } => task,
        { Purpose: UsagePurpose.Triage } => $"triage:{record.Session}",
        { Session: { } session } => session,
        _ => "(no session)"
    };
}
