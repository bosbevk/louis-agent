using System.Diagnostics;
using LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Writers.CallRecords;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Processes;

/// <summary>
/// Recovery across processes on one collection, on MongoDB and on DocumentDB, each where its variable names a server:
/// writers that never opened each hold an effect's start, and a writer opening at once waits out their leases, so a
/// killed one's start alone is ended unknown in that one open, and a live one's is left. Only the leases, judged by the
/// database's clock, say which is which.
/// </summary>
[TestFixture("AUDIT_MONGO_TEST__URL")]
[TestFixture("AUDIT_DOCUMENTDB_TEST__URL")]
[Category("Integration")]
public class RecoveryAcrossProcessesTests(string setting)
{
    /// <summary>The lease the test host's writers hold.</summary>
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(5);

    /// <summary>What the open may take beyond the lease it waits out, for the database's round trips.</summary>
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(2);

    /// <summary>The test's own database.</summary>
    private AuditDatabase? _database;

    /// <summary>The folder the go file is made in.</summary>
    private DirectoryInfo? _folder;

    /// <summary>A database of the test's own, set up, and a folder for the go file.</summary>
    [SetUp]
    public async Task SetUpTheDatabase()
    {
        _database = await AuditDatabase.SetUpAsync(setting);
        _folder = Directory.CreateTempSubdirectory("audit-mongo-recovery-");
    }

    /// <summary>Drops the test's database, and deletes its folder.</summary>
    [TearDown]
    public async Task DropTheDatabase()
    {
        if (_database is not null) await _database.DropAsync();
        _folder?.Delete(recursive: true);
    }

    /// <summary>
    /// A writer killed holding a start has it ended unknown by a host that opens at once, in that one open, and a live
    /// writer's start is left.
    /// </summary>
    [Test]
    public async Task AKilledWritersStart_IsEndedUnknownByTheOpenRightAfter_AndALiveOnesLeft()
    {
        string go = Path.Combine(_folder!.FullName, "go");
        using Process killed = MongoWriterProcess.Start(setting, Database.Url, 1, "killed", go, holds: true);
        using Process alive = MongoWriterProcess.Start(setting, Database.Url, 1, "alive", go, holds: true);
        try
        {
            await File.WriteAllTextAsync(go, "");
            await MongoWriterProcess.WrittenAsync(killed);
            await MongoWriterProcess.WrittenAsync(alive);
            await MongoWriterProcess.KilledAsync(killed);
            var store = MongoAuditStore.Create(Database.Options, TimeProvider.System, new HostLimits());
            var sink = new ChainedAuditSink(store);

            int onceGone = await sink.OpenAsync(CancellationToken.None);
            int again = await sink.OpenAsync(CancellationToken.None);

            var summaries = await SummariesAsync(Database);
            Assert.Multiple(() =>
            {
                Assert.That((onceGone, again), Is.EqualTo((1, 0)));
                Assert.That(summaries[^1], Is.EqualTo((store.Writer, "killed-1", (AuditStage?)AuditStage.Ended,
                    (AuditOutcome?)AuditOutcome.Unknown)));
                Assert.That(summaries.Count(summary => summary.Item2 == "alive-1"), Is.EqualTo(1));
            });
        }
        finally
        {
            await MongoWriterProcess.KilledAsync(killed);
            await MongoWriterProcess.KilledAsync(alive);
        }
    }

    /// <summary>
    /// A live writer holding a start is left alone, and the open waits out what its lease has left, which a writer
    /// renewing at half its lease keeps between half a lease and one, and never longer.
    /// </summary>
    [Test]
    public async Task ALiveWriter_IsLeftAlone_AndDelaysTheOpenByAtMostOneLease()
    {
        string go = Path.Combine(_folder!.FullName, "go");
        using Process alive = MongoWriterProcess.Start(setting, Database.Url, 1, "alive", go, holds: true);
        try
        {
            await File.WriteAllTextAsync(go, "");
            await MongoWriterProcess.WrittenAsync(alive);
            var sink = new ChainedAuditSink(MongoAuditStore.Create(Database.Options, TimeProvider.System,
                new HostLimits()));

            var opening = Stopwatch.StartNew();
            int ended = await sink.OpenAsync(CancellationToken.None);
            TimeSpan took = opening.Elapsed;

            Assert.Multiple(() =>
            {
                Assert.That(ended, Is.Zero);
                Assert.That(took, Is.InRange(Lease / 2 - Margin, Lease + Margin));
            });
        }
        finally
        {
            await MongoWriterProcess.KilledAsync(alive);
        }
    }

    /// <summary>The test's database.</summary>
    private AuditDatabase Database => _database!;
}
