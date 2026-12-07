using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Messages;
using LouisAgent.Core.Hosting.Messages;
using LouisAgent.Core.Hosting.Messages.Holes.Audit;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Hosting.Audit;

/// <summary>
/// Opens where a host records every tool call: the program's own sink, else the chained file under its log folder,
/// recovered before any engine runs a tool.
/// </summary>
public static class AuditRecord
{
    private static readonly ILogger Log = AgentLogging.LoggerFactory.CreateLogger(typeof(AuditRecord));

    /// <summary>The folder under <c>Agent:LogDirectory</c> the file is kept in.</summary>
    public const string Folder = "audit";

    /// <summary>
    /// The program's own sink, else the file under the log folder, waiting for another writer as long as the host's
    /// limits say. With neither, the host doesn't start, naming the setting.
    /// </summary>
    public static IAuditSink Open(AgentOptions agent, HostLimits limits, IAuditSink? own)
    {
        IAuditSink record = own is null ? FileUnder(agent.LogDirectory, limits) : Owned(own);
        Recover(record);
        return record;
    }

    /// <summary>Says where the file is and, fact by fact, how durable a flushed write is on this OS.</summary>
    internal static void Say(string folder, AuditGuarantee guarantee)
    {
        if (guarantee.IsFull)
        {
            var full = new AuditRecordFullHoles(folder);
            Log.Log(LogLevel.Information, HostingLogMessage.AuditRecordFull, full);
            return;
        }

        var at = new AuditRecordAtHoles(folder);
        Log.Log(LogLevel.Information, HostingLogMessage.AuditRecordAt, at);
        // Each fact this OS doesn't establish is said on its own, so a weaker guarantee never reads as the full one.
        if (!guarantee.DataAcknowledged) Log.Log(LogLevel.Warning, HostingLogMessage.AuditDataNotAcknowledged);
        if (!guarantee.ReachesPersistentMedia)
            Log.Log(LogLevel.Warning, HostingLogMessage.AuditPersistenceNotEstablished);
        if (!guarantee.NewNamesDurable) Log.Log(LogLevel.Warning, HostingLogMessage.AuditNewNamesNotEstablished);
    }

    // The chained file in its own folder under the log folder, its guarantee said as it opens. With no folder there
    // is nowhere to record a call, so the host stops here rather than start with every tool refused.
    private static ChainedAuditSink FileUnder(string? logDirectory, HostLimits limits)
    {
        if (logDirectory is null)
            throw new InvalidOperationException(MessageText.Format(ConfigErrorMessage.AuditWithoutFolder));

        var store = AuditFileStore.Create(Path.Combine(logDirectory, Folder), new OsFileLock(), new OsFolderSync(),
            TimeProvider.System, limits);
        Say(store.Where, store.Guarantee);
        return new ChainedAuditSink(store);
    }

    // A program's own sink claims no guarantee the host could name.
    private static IAuditSink Owned(IAuditSink own)
    {
        var named = new AuditRecordOwnSinkHoles(own.GetType().Name);
        Log.Log(LogLevel.Information, HostingLogMessage.AuditRecordOwnSink, named);
        return own;
    }

    // Waited for here, as the price table's load is, so no engine runs a tool before a gone process's calls are ended.
    private static void Recover(IAuditSink record)
    {
        int unknown = record.RecoverAsync(CancellationToken.None).GetAwaiter().GetResult();
        if (unknown == 0) return;

        var recovered = new AuditCallsRecoveredUnknownHoles(unknown);
        Log.Log(LogLevel.Warning, HostingLogMessage.AuditCallsRecoveredUnknown, recovered);
    }
}
