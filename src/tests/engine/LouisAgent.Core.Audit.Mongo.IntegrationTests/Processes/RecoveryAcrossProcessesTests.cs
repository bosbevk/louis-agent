using System.Diagnostics;
using LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Writers.CallRecords;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Processes;

/// <summary>
/// Recovery across processes on one collection, on MongoDB and on DocumentDB, each where its variable names a server:
/// two writers that never opened each hold an effect's start; while both run neither start is ended, and once one is
/// killed, a writer opening after its lease has ended revokes it and ends its start alone as unknown, once. Only the
/// leases, judged by the database's clock, say which is which.
/// </summary>
[TestFixture("AUDIT_MONGO_TEST_URL")]
[TestFixture("AUDIT_DOCUMENTDB_TEST_URL")]
[Category("Integration")]
public class RecoveryAcrossProcessesTests(string setting)
{
    /// <summary>How long an open that ends nothing waits before it asks again.</summary>
    private static readonly TimeSpan Retry = TimeSpan.FromMilliseconds(250);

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

    /// <summary>A live writer's start is left; a killed writer's start alone is ended unknown, once.</summary>
    [Test]
    public async Task AKilledWritersStart_IsEndedUnknownAfterItsLease_AndALiveOnesLeft()
    {
        string go = Path.Combine(_folder!.FullName, "go");
        using Process killed = MongoWriterProcess.Start(setting, Database.Url, 1, "killed", go, holds: true);
        using Process alive = MongoWriterProcess.Start(setting, Database.Url, 1, "alive", go, holds: true);
        try
        {
            await File.WriteAllTextAsync(go, "");
            await MongoWriterProcess.WrittenAsync(killed);
            await MongoWriterProcess.WrittenAsync(alive);
            var store = MongoAuditStore.Create(Database.Options, TimeProvider.System, new HostLimits());
            var sink = new ChainedAuditSink(store);

            int whileBothLive = await sink.OpenAsync(CancellationToken.None);
            await MongoWriterProcess.KilledAsync(killed);
            int onceGone = await RecoveredOnceGoneAsync(sink);
            int again = await sink.OpenAsync(CancellationToken.None);

            var summaries = await SummariesAsync(Database);
            Assert.Multiple(() =>
            {
                Assert.That((whileBothLive, onceGone, again), Is.EqualTo((0, 1, 0)));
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

    /// <summary>The test's database.</summary>
    private AuditDatabase Database => _database!;

    /// <summary>
    /// Opens again and again until a start is ended or the patience runs out: the killed writer's lease ends by the
    /// database's clock some seconds after it dies, and an open before then ends nothing and writes nothing.
    /// </summary>
    private static async Task<int> RecoveredOnceGoneAsync(ChainedAuditSink sink)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            int ended = await sink.OpenAsync(CancellationToken.None);
            if (ended > 0 || waited.Elapsed > MongoWriterProcess.Patience) return ended;

            await Task.Delay(Retry);
        }
    }
}
