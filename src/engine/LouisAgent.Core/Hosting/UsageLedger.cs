using LouisAgent.Abstractions.Logging;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting.Messages;
using LouisAgent.Core.Hosting.Messages.Holes.Ledger;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Messages;
using LouisAgent.Core.Usage.Messages.Holes;
using LouisAgent.Core.Usage.Reports;
using LouisAgent.Core.Usage.Sinks;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Hosting;

/// <summary>
/// Opens the ledger a host writes every model request to, priced, and keeps a running total of it that a budget
/// reads.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0007-measure-every-request.md">ADR 0007: measure every request</seealso>
public static class UsageLedger
{
    private static readonly ILogger Log = AgentLogging.For<PricingUsageSink>();

    /// <summary>
    /// The usage ledger, usage-YYYY-MM.jsonl in Agent:LogDirectory, each record priced from the price table, under a
    /// running total that has already counted this month's file. None when Agent:UsageLedger is off or there is no log
    /// folder
    /// (with a warning, since the ledger was wanted). A malformed price table throws, so a host doesn't start on wrong
    /// prices; a line of the month that isn't a record is logged and left out, so it doesn't stop the host.
    /// </summary>
    /// <param name="agent">The host's settings: whether there's a ledger, and its folder.</param>
    /// <param name="limits">The host's limits, which loading the prices here waits by.</param>
    /// <param name="prices">
    /// Already loaded prices
    /// (<see cref="AgentHost.Build(LlmOptions, AgentOptions, ILlmClientFactory, AgentCatalog, HostServices)"/>
    /// loads them once); null loads them here.
    /// </param>
    public static SpendTally? Open(AgentOptions agent, HostLimits limits, PriceTable? prices = null)
    {
        if (!agent.UsageLedger) return null;
        if (agent.LogDirectory is null)
        {
            Log.Log(LogLevel.Warning, HostingLogMessage.LedgerOff);
            return null;
        }

        var ledgerAt = new LedgerAtHoles(Path.Combine(agent.LogDirectory, "usage-YYYY-MM.jsonl"));
        Log.Log(LogLevel.Information, HostingLogMessage.LedgerAt, ledgerAt);
        var table = prices ?? PriceTableLoader.Load(agent, limits);
        var priced = new PricingUsageSink(new JsonlUsageSink(agent.LogDirectory), table);

        // The month already written is counted now, so a restart forgets nothing a budget has seen.
        var tally = new SpendTally(priced, TimeProvider.System, table);
        var today = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime);
        tally.Seed(UsageReport.ReadMonth(agent.LogDirectory, today, SaySkipped));
        return tally;
    }

    /// <summary>Logs a line of the month's ledger that isn't a record, which the running total leaves out.</summary>
    private static void SaySkipped(NotAUsageRecordHoles line)
    {
        var skipped = LedgerLineSkippedHoles.Of(line);
        Log.Log(LogLevel.Warning, UsageLogMessage.LedgerLineSkipped, skipped);
    }
}
