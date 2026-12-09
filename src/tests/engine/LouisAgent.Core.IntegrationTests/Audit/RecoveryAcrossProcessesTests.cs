using System.Diagnostics;
using System.Text.Json;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;

namespace LouisAgent.Core.IntegrationTests.Audit;

/// <summary>
/// Recovery across processes: a start whose writer's process is alive is left, however long it has run, and once
/// that process is killed, its start is ended as unknown, once. Only the OS's lock says which is which.
/// </summary>
[Category("Integration")]
public class RecoveryAcrossProcessesTests
{
    private static readonly TimeSpan Retry = TimeSpan.FromMilliseconds(50);

    /// <summary>Two live writers' starts are left; one killed, its start alone is ended unknown, once.</summary>
    [Test]
    public async Task AKilledWritersStart_IsEndedUnknown_AndALiveOnesLeft()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("audit-recovery-");
        string go = Path.Combine(folder.FullName, "go");
        using Process killed = AuditWriterProcess.Start(folder.FullName, 1, "killed", go, holds: true);
        using Process alive = AuditWriterProcess.Start(folder.FullName, 1, "alive", go, holds: true);
        try
        {
            await File.WriteAllTextAsync(go, "");
            await AuditWriterProcess.WrittenAsync(killed);
            await AuditWriterProcess.WrittenAsync(alive);
            ChainedAuditSink sink = Sink(folder.FullName);
            Assert.That(Records(folder.FullName), Has.Count.EqualTo(2), "both starts are where the store reads");

            int whileBothLive = await sink.OpenAsync(CancellationToken.None);
            await AuditWriterProcess.KilledAsync(killed);
            int onceKilled = await RecoveredOnceGoneAsync(sink);
            int again = await sink.OpenAsync(CancellationToken.None);

            // On the OS's own locks, the killed writer's lock file is cleared away and the live one's stays.
            bool killedsStays = HasLockFile(folder.FullName, WriterOf(folder.FullName, "killed-1"));
            bool alivesStays = HasLockFile(folder.FullName, WriterOf(folder.FullName, "alive-1"));

            Assert.Multiple(() =>
            {
                Assert.That((whileBothLive, onceKilled, again), Is.EqualTo((0, 1, 0)));
                Assert.That(Records(folder.FullName).Last(), Is.EqualTo(("killed-1", "ended", "unknown")));
                Assert.That((killedsStays, alivesStays), Is.EqualTo((false, true)));
            });
        }
        finally
        {
            await AuditWriterProcess.KilledAsync(killed);
            await AuditWriterProcess.KilledAsync(alive);
            folder.Delete(recursive: true);
        }
    }

    /// <summary>The audit record over the folder, as this process's writer of it.</summary>
    private static ChainedAuditSink Sink(string folder) =>
        new(AuditFileStore.Create(folder, new OsFileLock(), new OsFolderSync(), TimeProvider.System,
            new HostLimits()));

    // An OS may let a dead process's lock go a moment after the process ends, so recovery is asked again until it
    // ends something; a recovery that ends nothing writes nothing.
    private static async Task<int> RecoveredOnceGoneAsync(ChainedAuditSink sink)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            int ended = await sink.OpenAsync(CancellationToken.None);
            if (ended > 0 || waited.Elapsed > AuditWriterProcess.Patience) return ended;

            await Task.Delay(Retry);
        }
    }

    /// <summary>Each call's operation, stage and outcome, in the order written; the writers' claims left out.</summary>
    private static List<(string?, string?, string?)> Records(string folder) =>
    [
        .. Calls(folder).Select(record => (record.GetProperty("operation").GetString(),
            record.GetProperty("stage").GetString(), record.GetProperty("outcome").GetString())),
    ];

    /// <summary>The writer whose start is that operation's.</summary>
    private static string WriterOf(string folder, string operation) =>
        Calls(folder).First(record => record.GetProperty("operation").GetString() == operation)
            .GetProperty("writer").GetString()!;

    /// <summary>Whether that writer's lock file is still in the format's folder.</summary>
    private static bool HasLockFile(string folder, string writer) =>
        File.Exists(Path.Combine(AuditFormat.FolderIn(folder), $"writer-{writer}.lock"));

    /// <summary>Every call record in the folder, in the order written.</summary>
    private static IEnumerable<JsonElement> Calls(string folder) =>
        Directory.GetFiles(AuditFormat.FolderIn(folder), "audit-*.jsonl").Order(StringComparer.Ordinal)
            .SelectMany(File.ReadAllLines)
            .Select(line =>
            {
                using JsonDocument envelope = JsonDocument.Parse(line);
                return envelope.RootElement.GetProperty("record").Clone();
            })
            .Where(record => record.GetProperty("kind").GetString() == "call");
}
