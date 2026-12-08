using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Choices;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Hashing;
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
/// Opens where a host records every tool call: the program's own sink, else the chained file in the folder named for
/// it or under the log folder, recovered before any engine runs a tool.
/// </summary>
public static class AuditRecord
{
    private static readonly ILogger Log = AgentLogging.LoggerFactory.CreateLogger(typeof(AuditRecord));

    /// <summary>The folder under <c>Agent:LogDirectory</c> the file is kept in.</summary>
    public const string Folder = "audit";

    /// <summary>
    /// The program's own sink, else the file in its folder, waiting for another writer as long as the host's limits
    /// say. With neither, the host doesn't start, naming the settings.
    /// </summary>
    public static IAuditSink Open(AgentOptions agent, HostLimits limits, IAuditSink? own)
    {
        IAuditSink record = own is null ? FileIn(FolderOf(agent), limits) : Owned(own);
        SayKeys(AuditHashKey.Of(agent));
        OpenTheRecord(record);
        return record;
    }

    // Each key is named by its id alone, so a reader can match a line to its key and the key is never written.
    private static void SayKeys(AuditHashKey operators)
    {
        var keys = new AuditHashKeysHoles(operators.Id, operators.Source.Wire(), AuditHashKey.Process.Id);
        Log.Log(LogLevel.Information, HostingLogMessage.AuditHashKeys, keys);
    }

    /// <summary>The folder the file is kept in: the one named for it, else audit/ under the log folder.</summary>
    public static string? FolderOf(AgentOptions agent) =>
        agent.AuditDirectory ?? (agent.LogDirectory is null ? null : Path.Combine(agent.LogDirectory, Folder));

    /// <summary>Says where the file is and, fact by fact, how durable a flushed write is in its folder.</summary>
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
        // Each fact the folder doesn't establish is said on its own, so a weaker guarantee never reads as the full one.
        // Every sink acknowledges its flush, so that fact is never missing.
        if (!guarantee.ReachesPersistentMedia)
            Log.Log(LogLevel.Warning, HostingLogMessage.AuditPersistenceNotEstablished);
        if (!guarantee.NewNamesDurable) Log.Log(LogLevel.Warning, HostingLogMessage.AuditNewNamesNotEstablished);
    }

    // The chained file in its folder, its guarantee said as it opens. With no folder there is nowhere to record a
    // call, so the host stops here rather than start with every tool refused.
    private static ChainedAuditSink FileIn(string? folder, HostLimits limits)
    {
        if (folder is null)
            throw new InvalidOperationException(MessageText.Format(ConfigErrorMessage.AuditWithoutFolder));

        var store = AuditFileStore.Create(folder, new OsFileLock(), new OsFolderSync(), TimeProvider.System, limits);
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
    private static void OpenTheRecord(IAuditSink record)
    {
        int unknown = record.OpenAsync(CancellationToken.None).GetAwaiter().GetResult();
        if (unknown == 0) return;

        var recovered = new AuditCallsRecoveredUnknownHoles(unknown);
        Log.Log(LogLevel.Warning, HostingLogMessage.AuditCallsRecoveredUnknown, recovered);
    }
}
