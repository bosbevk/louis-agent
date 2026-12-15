using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Settings;
using LouisAgent.Choices;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Messages;
using LouisAgent.Core.Config.Messages.Holes.Audit;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Messages;
using LouisAgent.Core.Hosting.Messages.Holes.Audit;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Hosting.Audit;

/// <summary>
/// Opens where a host records every tool call: the program's own sink, else the store <c>Agent:AuditStore</c> names,
/// the chained file in the folder named for it or under the log folder, or a composed database's; recovered before
/// any engine runs a tool.
/// </summary>
public static class AuditRecord
{
    private static readonly ILogger Log = AgentLogging.LoggerFactory.CreateLogger(typeof(AuditRecord));

    /// <summary>The folder under <c>Agent:LogDirectory</c> the file is kept in.</summary>
    public const string Folder = "audit";

    /// <summary>
    /// The program's own sink, else the store <c>Agent:AuditStore</c> names: the file in its folder, waiting for
    /// another writer as long as the host's limits say, or the database the host composed. With no folder, with that
    /// folder inside <c>Agent:WorkspaceRoot</c>, with a database nothing composed, or with the setting at a database
    /// beside the program's own sink, the host doesn't start, naming the settings.
    /// </summary>
    public static IAuditSink Open(AgentOptions agent, HostLimits limits, HostServices services)
    {
        IAuditSink record = ChooseSink(agent, limits, services);
        SayKeys(AuditHashKey.Of(agent));
        OpenTheRecord(record);
        return record;
    }

    /// <summary>A program's own sink wins, and only beside the file setting; else the setting picks the store.</summary>
    private static IAuditSink ChooseSink(AgentOptions agent, HostLimits limits, HostServices services)
    {
        if (services.Audit is { } own) return Owned(agent, own);

        return agent.AuditStore == AuditStoreKind.File
            ? FileIn(agent, limits)
            : OpenDatabaseStore(agent, limits, services);
    }

    /// <summary>
    /// The store the host composed for the setting, its place said in the database's own words. With none composed
    /// the host stops here rather than start with every tool refused.
    /// </summary>
    private static ChainedAuditSink OpenDatabaseStore(AgentOptions agent, HostLimits limits, HostServices services)
    {
        AuditStoreOpener? opener = services.AuditStores?.FirstOrDefault(composed => composed.Kind == agent.AuditStore);
        if (opener is null)
        {
            var notComposed = new AuditStoreNotComposedHoles(agent.AuditStore.Wire());
            throw new InvalidOperationException(
                MessageText.Format(ConfigErrorMessage.AuditStoreNotComposed, notComposed));
        }

        IAuditStore store = opener.Open(agent, limits);
        var inDatabase = new AuditRecordInDatabaseHoles(store.Where);
        Log.Log(LogLevel.Information, HostingLogMessage.AuditRecordInDatabase, inDatabase);
        return new ChainedAuditSink(store);
    }

    /// <summary>
    /// Each key is named by its id alone, so a reader can match a line to its key and the key is never written.
    /// </summary>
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

    /// <summary>
    /// The chained file in its folder, its guarantee said as it opens. With no folder there is nowhere to record a
    /// call, so the host stops here rather than start with every tool refused.
    /// </summary>
    private static ChainedAuditSink FileIn(AgentOptions agent, HostLimits limits)
    {
        if (FolderOf(agent) is not { } folder)
            throw new InvalidOperationException(MessageText.Format(ConfigErrorMessage.AuditWithoutFolder));

        RefuseInsideTheWorkspace(agent, folder);
        var store = AuditFileStore.Create(folder, new OsFileLock(), new OsFolderSync(), TimeProvider.System, limits);
        Say(store.Where, store.Guarantee);
        return new ChainedAuditSink(store);
    }

    /// <summary>
    /// Keeps the record where the agent's file tools can't reach it: a folder the workspace holds, through any link on
    /// the way, stops the host before anything is made, and so does a workspace there is nothing to compare with.
    /// </summary>
    private static void RefuseInsideTheWorkspace(AgentOptions agent, string folder)
    {
        if (SettingText.Given(agent.WorkspaceRoot) is null)
            throw new InvalidOperationException(MessageText.Format(ConfigErrorMessage.AuditWithoutWorkspace));

        ResolvedFolder audit = Resolve(folder);
        ResolvedFolder workspace = Resolve(agent.WorkspaceRoot);
        if (!audit.IsInside(workspace)) return;

        var inside = new AuditFolderInsideWorkspaceHoles(folder, SayWhereItLeads(folder, audit), SettingOf(agent),
            agent.WorkspaceRoot, SayWhereItLeads(agent.WorkspaceRoot, workspace));
        throw new InvalidOperationException(MessageText.Format(ConfigErrorMessage.AuditFolderInsideWorkspace, inside));
    }

    /// <summary>
    /// Says where a folder as it was given leads, only when a link sends it somewhere else, so a plain path is named
    /// once.
    /// </summary>
    private static string SayWhereItLeads(string given, ResolvedFolder resolved)
    {
        if (AuditFolder.Comparer.Equals(given, resolved.FullPath)) return "";

        var leadsTo = new FolderLeadsToHoles(resolved.FullPath);
        return MessageText.Format(ConfigErrorMessage.FolderLeadsTo, leadsTo);
    }

    /// <summary>
    /// Resolves a folder through its links; one the file system can't follow stops the host, naming it and the error,
    /// so the comparison is never skipped.
    /// </summary>
    private static ResolvedFolder Resolve(string folder)
    {
        try
        {
            return ResolvedFolder.Of(folder);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
                                          or NotSupportedException)
        {
            var unresolvable = new AuditFolderUnresolvableHoles(folder, error.Message);
            throw new InvalidOperationException(
                MessageText.Format(ConfigErrorMessage.AuditFolderUnresolvable, unresolvable), error);
        }
    }

    /// <summary>The setting the folder came from: the one named for the record, else the log folder its audit/ is under.</summary>
    private static string SettingOf(AgentOptions agent) => ConfigurationPath.Combine(CoreSettingsBinding.AgentSection,
        agent.AuditDirectory is null ? nameof(AgentOptions.LogDirectory) : nameof(AgentOptions.AuditDirectory));

    /// <summary>
    /// A program's own sink claims no guarantee the host could name, and takes the place of the setting's store only
    /// while the setting is left at file.
    /// </summary>
    private static IAuditSink Owned(AgentOptions agent, IAuditSink own)
    {
        if (agent.AuditStore != AuditStoreKind.File)
        {
            var beside = new AuditStoreBesideOwnSinkHoles(agent.AuditStore.Wire(), own.GetType().Name);
            throw new InvalidOperationException(MessageText.Format(ConfigErrorMessage.AuditStoreBesideOwnSink, beside));
        }

        var named = new AuditRecordOwnSinkHoles(own.GetType().Name);
        Log.Log(LogLevel.Information, HostingLogMessage.AuditRecordOwnSink, named);
        return own;
    }

    /// <summary>
    /// Waited for here, as the price table's load is, so no engine runs a tool before a gone process's calls are ended.
    /// </summary>
    private static void OpenTheRecord(IAuditSink record)
    {
        int unknown = record.OpenAsync(CancellationToken.None).GetAwaiter().GetResult();
        if (unknown == 0) return;

        var recovered = new AuditCallsRecoveredUnknownHoles(unknown);
        Log.Log(LogLevel.Warning, HostingLogMessage.AuditCallsRecoveredUnknown, recovered);
    }
}
