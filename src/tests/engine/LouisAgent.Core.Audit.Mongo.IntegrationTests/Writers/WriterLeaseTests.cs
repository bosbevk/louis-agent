using System.Text;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.Time.Testing;
using MongoDB.Bson;
using MongoDB.Driver;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Writers.CallRecords;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Writers;

/// <summary>
/// A MongoDB writer's lease, on MongoDB and on DocumentDB, each where its variable names a server: its document made
/// with the store and renewed though the store never opens, one per collection in a process, and a writer that refuses
/// once its lease is revoked or its renewals fail past half of it, by its own clock. A writer paused past its lease is
/// revoked by another, and its late end still lands, chained after its unknown end, which no lease without fencing
/// prevents.
/// </summary>
/// <remarks>
/// A writer's own clock is faked where the test needs it to stand still or jump, since the database's can't be. The
/// paused writer reaches the server through a network of its own, so it is a writer of its own in this process.
/// </remarks>
[TestFixture("AUDIT_MONGO_TEST__URL")]
[TestFixture("AUDIT_DOCUMENTDB_TEST__URL")]
[Category("Integration")]
public class WriterLeaseTests(string setting)
{
    /// <summary>The shortest lease a writer may be given, which the tests that wait on a lease use.</summary>
    private static readonly TimeSpan ShortestLease = TimeSpan.FromSeconds(5);

    /// <summary>The host's limits at their defaults.</summary>
    private static readonly HostLimits Limits = new();

    /// <summary>The test's own database.</summary>
    private AuditDatabase? _database;

    /// <summary>The second way to the test's server, which a test can cut or make a writer of its own through.</summary>
    private FaultyNetwork? _network;

    /// <summary>A database of the test's own, set up, and a second way to its server.</summary>
    [SetUp]
    public async Task SetUpTheDatabase()
    {
        _database = await AuditDatabase.SetUpAsync(setting);
        _network = FaultyNetwork.To(_database.Url);
    }

    /// <summary>Closes the network, and drops the test's database.</summary>
    [TearDown]
    public async Task DropTheDatabase()
    {
        if (_network is not null) await _network.DisposeAsync();
        if (_database is not null) await _database.DropAsync();
    }

    /// <summary>A store made and never opened has its writer's document, renewed while the process runs.</summary>
    [Test]
    public async Task AStoreMadeAndNeverOpened_HasItsWritersDocument_AndRenewsIt()
    {
        var options = Database.Options with { WriterLease = ShortestLease };
        MongoAuditStore store = MongoAuditStore.Create(options, TimeProvider.System, Limits);
        BsonDocument? made = await WriterDocumentAsync(store.Writer);
        Assert.That(made, Is.Not.Null, "the store made no writer's document");

        await Task.Delay(ShortestLease / 2);

        BsonDocument? renewed = await WriterDocumentAsync(store.Writer);
        Assert.Multiple(() =>
        {
            Assert.That((made![LeaseMs].ToInt64(), made[Revoked].AsBoolean), Is.EqualTo((5_000L, false)));
            Assert.That(renewed![RenewedAt].ToUniversalTime(), Is.GreaterThan(made[RenewedAt].ToUniversalTime()));
        });
    }

    /// <summary>Two stores of one collection in one process make one writer's document between them.</summary>
    [Test]
    public async Task TwoStoresOfOneCollection_MakeOneWritersDocument()
    {
        MongoAuditStore first = MongoAuditStore.Create(Database.Options, TimeProvider.System, Limits);
        MongoAuditStore.Create(Database.Options, TimeProvider.System, Limits);

        List<BsonDocument> writers = await Database.Writers.Find(Filter.Empty).ToListAsync();

        Assert.That(writers.Select(writer => writer["_id"].AsString), Is.EqualTo(new[] { first.Writer }));
    }

    /// <summary>A writer whose renewal finds it revoked refuses its next call, writing nothing, and the sink stops.</summary>
    [Test]
    public async Task AWriterWhoseRenewalFindsItRevoked_RefusesItsNextCall()
    {
        MongoAuditStore store = MongoAuditStore.Create(Database.Options, new FakeTimeProvider(), Limits);
        var sink = new ChainedAuditSink(store);
        await Database.Writers.UpdateOneAsync(Filter.Eq("_id", store.Writer), Update.Set(Revoked, true));

        await store.ProcessWriter.Lease.RenewAsync();
        var refused = Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(End("op-1"), CancellationToken.None));

        long lines = await Database.Lines.CountDocumentsAsync(Filter.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain("another writer revoked the lease"));
            Assert.That(lines, Is.Zero);
            Assert.That(sink.EnsureReady, Throws.InstanceOf<AuditUnavailableException>());
        });
    }

    /// <summary>
    /// A writer whose renewals fail until half its lease has passed, by its own clock, refuses its next call, writing
    /// nothing, and the sink stops.
    /// </summary>
    [Test]
    public async Task AWriterWhoseRenewalsFailPastHalfItsLease_RefusesItsNextCall()
    {
        var clock = new FakeTimeProvider();
        MongoAuditStore store = MongoAuditStore.Create(Network.Through(Database.Url), clock, Limits);
        var sink = new ChainedAuditSink(store);
        Network.GoAwayNow();

        clock.Advance(TimeSpan.FromSeconds(16));
        var refused = Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(End("op-1"), CancellationToken.None));

        long lines = await Database.Lines.CountDocumentsAsync(Filter.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain("renewed no lease within 00:00:15"));
            Assert.That(lines, Is.Zero);
            Assert.That(sink.EnsureReady, Throws.InstanceOf<AuditUnavailableException>());
        });
    }

    /// <summary>
    /// A writer whose renewals fail while its insert's answer is held past half its lease, by its own clock, is refused
    /// once the line is in, and the sink stops, the line in the collection.
    /// </summary>
    [Test]
    public async Task AWriterWhoseLeaseLapsesWhileItsAnswerIsHeld_IsRefusedOnceTheLineIsIn()
    {
        var clock = new FakeTimeProvider();
        MongoAuditStore store = MongoAuditStore.Create(Network.Through(Database.Url), clock, Limits);
        var sink = new ChainedAuditSink(store);
        Network.HoldTheNextAnswer();
        Network.LoseTheWritersUpdates();

        Task write = sink.WriteAsync(End("op-1"), CancellationToken.None);
        await UntilALineLandsAsync();
        clock.Advance(TimeSpan.FromSeconds(16));
        Network.Release();

        var refused = Assert.CatchAsync<AuditUnavailableException>(() => write);
        long lines = await Database.Lines.CountDocumentsAsync(Filter.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain("renewed no lease within 00:00:15"));
            Assert.That(lines, Is.EqualTo(1));
            Assert.That(sink.EnsureReady, Throws.InstanceOf<AuditUnavailableException>());
        });
    }

    /// <summary>A renewal the server never answers ends within half the lease, so the timer's next one can be sent.</summary>
    [Test]
    public async Task ARenewalTheServerNeverAnswers_EndsWithinHalfTheLease()
    {
        var options = Network.Through(Database.Url) with { WriterLease = ShortestLease };
        MongoAuditStore store = MongoAuditStore.Create(options, TimeProvider.System, Limits);
        Network.StallTheNextUpdate(WritersCollection);

        Task renewal = store.ProcessWriter.Lease.RenewAsync();
        Task finished = await Task.WhenAny(renewal, Task.Delay(ShortestLease * 2));

        Assert.That(finished, Is.SameAs(renewal), "the renewal was still waiting");
    }

    /// <summary>
    /// A writer whose renewals succeed keeps writing once more than half its first lease has passed, by its own clock.
    /// </summary>
    [Test]
    public async Task AWriterWhoseRenewalsSucceed_KeepsWritingPastHalfItsFirstLease()
    {
        var clock = new FakeTimeProvider();
        MongoAuditStore store = MongoAuditStore.Create(Database.Options, clock, Limits);
        var sink = new ChainedAuditSink(store);

        // The second renewal is begun after any the timer began has ended, so it is sent at this moment.
        clock.Advance(TimeSpan.FromSeconds(10));
        await store.ProcessWriter.Lease.RenewAsync();
        await store.ProcessWriter.Lease.RenewAsync();
        clock.Advance(TimeSpan.FromSeconds(10));

        Assert.That(() => sink.WriteAsync(End("op-1"), CancellationToken.None), Throws.Nothing);
    }

    /// <summary>
    /// A writer paused past its lease, its clock and its renewals standing still, is revoked by another writer that
    /// ends its start as unknown; its own late end still lands, chained after the unknown end.
    /// </summary>
    [Test]
    public async Task APausedWriter_IsRevokedPastItsLease_AndItsLateEndChainsAfterItsUnknownEnd()
    {
        var options = Network.Through(Database.Url) with { WriterLease = ShortestLease };
        MongoAuditStore paused = MongoAuditStore.Create(options, new FakeTimeProvider(), Limits);
        var pausedSink = new ChainedAuditSink(paused);
        await pausedSink.WriteAsync(Start("op-1"), CancellationToken.None);

        await Task.Delay(ShortestLease + TimeSpan.FromSeconds(1));
        MongoAuditStore other = MongoAuditStore.Create(Database.Options, TimeProvider.System, Limits);
        int ended = await new ChainedAuditSink(other).OpenAsync(CancellationToken.None);
        await pausedSink.WriteAsync(End("op-1"), CancellationToken.None);

        var summaries = await SummariesAsync(Database);
        BsonDocument? pausedsDocument = await WriterDocumentAsync(paused.Writer);
        List<AuditLine> lines = await LinesAsync();
        Assert.Multiple(() =>
        {
            Assert.That(ended, Is.EqualTo(1));
            Assert.That(summaries, Is.EqualTo(new (string, string, AuditStage?, AuditOutcome?)[]
            {
                (paused.Writer, "op-1", AuditStage.Started, null),
                (other.Writer, "claim", null, null),
                (other.Writer, "op-1", AuditStage.Ended, AuditOutcome.Unknown),
                (paused.Writer, "op-1", AuditStage.Ended, AuditOutcome.Ran),
            }));
            Assert.That(lines[3].Envelope.Previous, Is.EqualTo(lines[2].Envelope.Hash));
            Assert.That(pausedsDocument?[Revoked].AsBoolean, Is.True);
        });
    }

    /// <summary>Waits, a few seconds at most, until the collection holds a line.</summary>
    private async Task UntilALineLandsAsync()
    {
        for (int tries = 0; tries < 50 && await Database.Lines.CountDocumentsAsync(Filter.Empty) == 0; tries++)
            await Task.Delay(TimeSpan.FromMilliseconds(100));
    }

    /// <summary>The test's database.</summary>
    private AuditDatabase Database => _database!;

    /// <summary>The second way to the test's server, which the test can cut.</summary>
    private FaultyNetwork Network => _network!;

    /// <summary>A writer's document, as the admin reads it, or none.</summary>
    private Task<BsonDocument?> WriterDocumentAsync(string writer) =>
        Database.Writers.Find(Filter.Eq("_id", writer)).FirstOrDefaultAsync()!;

    /// <summary>Every line of the database, in their places' order, each read as its envelope.</summary>
    private async Task<List<AuditLine>> LinesAsync() =>
    [
        .. (await Database.ReadLinesAsync()).Select(document =>
            AuditEnvelope.TryRead(Encoding.UTF8.GetBytes(document[Text].AsString), out AuditLine? line, out _)
                ? line
                : throw new AssertionException($"line {document["_id"]} doesn't read")),
    ];
}
