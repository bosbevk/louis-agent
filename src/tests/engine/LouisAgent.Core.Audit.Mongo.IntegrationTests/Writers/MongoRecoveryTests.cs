using LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Testing.Audit;
using Microsoft.Extensions.Time.Testing;
using MongoDB.Bson;
using MongoDB.Driver;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Writers.CallRecords;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Writers;

/// <summary>
/// Recovery at a MongoDB store's open, on MongoDB and on DocumentDB, each where its variable names a server: a gone
/// writer's start is ended once whoever opens next, the writer's checkpoint says how far its lines are settled, a start
/// it left after its checkpoint is ended at the next open, a writer with nothing open after its checkpoint costs no
/// read of the lines after it, and a line that can't be read, or a database that fails, stops the open with no line
/// written and the sink still taking calls.
/// </summary>
/// <remarks>
/// The third writer reaches the same server through a network of its own, so its place is another key to this
/// process's writers, and it is a writer of its own, as another process would be.
/// </remarks>
[TestFixture("AUDIT_MONGO_TEST__URL")]
[TestFixture("AUDIT_DOCUMENTDB_TEST__URL")]
[Category("Integration")]
public class MongoRecoveryTests(string setting)
{
    /// <summary>The writer whose process is gone, its lines and its document placed by the test.</summary>
    private const string Gone = "gone-writer";

    /// <summary>The test's own database.</summary>
    private AuditDatabase? _database;

    /// <summary>The second way to the test's server, which makes a third writer.</summary>
    private FaultyNetwork? _network;

    /// <summary>A database of the test's own, set up, and a second way to its server for a third writer.</summary>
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

    /// <summary>
    /// A gone writer's start is ended once: the open that ends it, a second open of the same writer and a third
    /// writer's open end nothing more, and the gone writer is revoked and settled through its last line.
    /// </summary>
    [Test]
    public async Task AGoneWritersStart_IsEndedOnce_ThenNeitherASecondOpenNorAThirdWriterEndsIt()
    {
        MongoAuditStore store = await WithAGoneWritersStartAsync("op-1");
        var sink = new ChainedAuditSink(store);

        int first = await sink.OpenAsync(CancellationToken.None);
        int second = await sink.OpenAsync(CancellationToken.None);
        MongoAuditStore third = ThirdWriter();
        int thirds = await new ChainedAuditSink(third).OpenAsync(CancellationToken.None);

        BsonDocument gone = await GoneWritersDocumentAsync();
        var summaries = await SummariesAsync(Database);
        Assert.Multiple(() =>
        {
            Assert.That((first, second, thirds), Is.EqualTo((1, 0, 0)));
            Assert.That(summaries,
                Is.EqualTo(new (string, string, AuditStage?, AuditOutcome?)[]
                {
                    (Gone, "op-1", AuditStage.Started, null), (store.Writer, "claim", null, null),
                    (store.Writer, "op-1", AuditStage.Ended, AuditOutcome.Unknown),
                    (third.Writer, "claim", null, null),
                }));
            Assert.That((gone[Revoked].AsBoolean, gone[SettledThrough].ToInt64()), Is.EqualTo((true, 1L)));
        });
    }

    /// <summary>
    /// After a crash between the unknown ends and the checkpoint, the next open ends nothing twice, and sets the
    /// checkpoint.
    /// </summary>
    [Test]
    public async Task AfterACrashBeforeTheCheckpoint_TheNextOpen_EndsNothingTwice_AndSetsIt()
    {
        MongoAuditStore store = await WithAGoneWritersStartAsync("op-1");
        await new ChainedAuditSink(store).OpenAsync(CancellationToken.None);
        await Database.Writers.UpdateOneAsync(Filter.Eq("_id", Gone), Update.Unset(SettledThrough));

        int ended = await new ChainedAuditSink(ThirdWriter()).OpenAsync(CancellationToken.None);

        BsonDocument gone = await GoneWritersDocumentAsync();
        Assert.Multiple(() =>
        {
            Assert.That(ended, Is.Zero);
            Assert.That(gone.GetValue(SettledThrough, BsonNull.Value), Is.EqualTo(new BsonInt64(1)));
        });
    }

    /// <summary>A start the gone writer's line lands with after its checkpoint is ended at the next open.</summary>
    [Test]
    public async Task AStartLandingAfterItsWritersCheckpoint_IsEndedAtTheNextOpen()
    {
        MongoAuditStore store = await WithAGoneWritersStartAsync("op-1");
        await new ChainedAuditSink(store).OpenAsync(CancellationToken.None);
        await AnotherWritersStore.PlaceAsync(store, Gone, Start("op-2"));

        MongoAuditStore third = ThirdWriter();
        int ended = await new ChainedAuditSink(third).OpenAsync(CancellationToken.None);

        var summaries = await SummariesAsync(Database);
        BsonDocument gone = await GoneWritersDocumentAsync();
        Assert.Multiple(() =>
        {
            Assert.That(ended, Is.EqualTo(1));
            Assert.That(summaries[^1], Is.EqualTo((third.Writer, "op-2", (AuditStage?)AuditStage.Ended,
                (AuditOutcome?)AuditOutcome.Unknown)));
            Assert.That(gone[SettledThrough].ToInt64(), Is.EqualTo(4));
        });
    }

    /// <summary>
    /// A gone writer with nothing open after its checkpoint costs no read of the lines after its start: a line there
    /// no recovery could read stops nothing.
    /// </summary>
    [Test]
    public async Task AGoneWriterWithNothingOpenAfterItsCheckpoint_CostsNoReadOfTheLinesAfter()
    {
        MongoAuditStore store = await WithAGoneWritersStartAsync("op-1");
        await new ChainedAuditSink(store).OpenAsync(CancellationToken.None);
        await PlaceByHandAsync(Database, "other", asAnEnvelope: false);
        await PlaceByHandAsync(Database, "other", asAnEnvelope: true);
        var third = new ChainedAuditSink(ThirdWriter());
        int ended = -1;

        Assert.That(async () => ended = await third.OpenAsync(CancellationToken.None), Throws.Nothing);
        Assert.That(ended, Is.Zero);
    }

    /// <summary>
    /// A gone writer's line that isn't a line stops the open, naming why, with nothing written, and the sink still
    /// takes calls; the revocation made first stands.
    /// </summary>
    [Test]
    public async Task AGoneWritersLineThatDoesntRead_StopsTheOpen_WritingNothing()
    {
        MongoAuditStore store = await WithAGoneWritersStartAsync("op-1");
        await PlaceByHandAsync(Database, Gone, asAnEnvelope: false);
        await PlaceByHandAsync(Database, "other", asAnEnvelope: true);
        var sink = new ChainedAuditSink(store);

        var stopped = Assert.CatchAsync<AuditUnavailableException>(() => sink.OpenAsync(CancellationToken.None));

        long lines = await Database.Lines.CountDocumentsAsync(Filter.Empty);
        BsonDocument gone = await GoneWritersDocumentAsync();
        Assert.Multiple(() =>
        {
            Assert.That(stopped?.Message, Does.Contain("Recovery wrote nothing").And.Contain("line 2 of"));
            Assert.That(lines, Is.EqualTo(3));
            Assert.That(sink.EnsureReady, Throws.Nothing);
            Assert.That(gone[Revoked].AsBoolean, Is.True);
        });
    }

    /// <summary>
    /// A read of the other writers the server never answers stops the open within the host's limit, writing no line,
    /// and the sink still takes calls.
    /// </summary>
    [Test]
    public async Task AStalledReadOfTheOtherWriters_StopsTheOpenWithinTheLimit_WritingNothing()
    {
        var limits = new HostLimits();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        MongoAuditStore third = ThirdWriter(limits, clock);
        _network!.StallTheNextFind(WritersCollection);

        await AssertTheOpenStopsWithinTheLimitAsync(third, limits, clock, linesBefore: 0);
    }

    /// <summary>A read of a gone writer's lines the server never answers stops the open the same way.</summary>
    [Test]
    public async Task AStalledReadOfAGoneWritersLines_StopsTheOpenWithinTheLimit_WritingNothing()
    {
        var limits = new HostLimits();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        MongoAuditStore third = await BesideAGoneWriterAsync(limits, clock);
        _network!.StallTheNextFind(LinesCollection);

        await AssertTheOpenStopsWithinTheLimitAsync(third, limits, clock, linesBefore: 1);
    }

    /// <summary>
    /// When the driver gives up on a stalled read, of the writers or of a gone writer's lines, before the host's limit
    /// does, the open is refused with the driver's reason, never the host's limit, writing no line, and the sink still
    /// takes calls.
    /// </summary>
    [TestCase(WritersCollection)]
    [TestCase(LinesCollection)]
    public async Task EveryFindStalled_TheDriverGivingUpFirst_StopsTheOpenWithItsReason_WritingNoLine(string collection)
    {
        MongoAuditStore third = await OnAStoppedClockBesideAGoneWriterAsync(
            new HostLimits { AuditLockTimeout = ShortLimit });
        _network!.StallEveryFind(collection);

        await AssertTheOpenStopsWithItsReasonAsync(third);
    }

    /// <summary>
    /// A server out of reach for as long as the address says the driver waits refuses the open with the driver's own
    /// timeout, never the host's longer limit.
    /// </summary>
    [Test]
    public async Task AServerOutOfReach_StopsTheOpenWithTheDriversTimeout_WritingNoLine()
    {
        var impatient = new MongoUrlBuilder($"{Database.Url}") { ServerSelectionTimeout = ShortLimit };
        var store = MongoAuditStore.Create(_network!.Through(impatient.ToMongoUrl()),
            new FakeTimeProvider(DateTimeOffset.UtcNow), new HostLimits());
        await PlaceAGoneWritersStartAsync(store, "op-1");
        _network.GoAwayNow();

        // The first open only finds the connection cut; the second waits for a server.
        Assert.CatchAsync<AuditUnavailableException>(() =>
            store.OpenAsync((_, _) => throw new InvalidOperationException("no line may be made"),
                CancellationToken.None).WaitAsync(ShortLimit * 10));
        await AssertTheOpenStopsWithItsReasonAsync<TimeoutException>(store, "A timeout occurred after ");
    }

    /// <summary>
    /// A dropped connection at every read, of the writers or of a gone writer's lines, refuses the open with the
    /// driver's reason, never as a wait that ran out and never with the address's password, writing no line, and the
    /// sink still takes calls.
    /// </summary>
    [TestCase(WritersCollection)]
    [TestCase(LinesCollection)]
    public async Task EveryFindCut_StopsTheOpenWithItsReason_WritingNoLine(string collection)
    {
        MongoAuditStore third = await OnAStoppedClockBesideAGoneWriterAsync(new HostLimits());
        _network!.CutEveryFind(collection);

        await AssertTheOpenStopsWithItsReasonAsync(third);
    }

    /// <summary>
    /// A revocation whose connection drops, which may have marked the gone writer, refuses the open the same way: no
    /// line is written, and the next open may revoke it again.
    /// </summary>
    [Test]
    public async Task ARevocationCut_StopsTheOpenWithItsReason_WritingNoLine()
    {
        MongoAuditStore third = await OnAStoppedClockBesideAGoneWriterAsync(new HostLimits());
        _network!.LoseTheWritersUpdates();

        await AssertTheOpenStopsWithItsReasonAsync(third);
    }

    /// <summary>The store's open is refused for a connection that failed, for the driver's reason.</summary>
    private Task AssertTheOpenStopsWithItsReasonAsync(MongoAuditStore store) =>
        AssertTheOpenStopsWithItsReasonAsync<MongoConnectionException>(store, "An exception occurred while");

    /// <summary>
    /// The store's open is refused with the driver's reason, naming no limit of the host's and showing no password,
    /// with the gone writer's line still the only one and the sink still taking calls.
    /// </summary>
    private async Task AssertTheOpenStopsWithItsReasonAsync<TFailure>(MongoAuditStore store, string reason)
        where TFailure : Exception
    {
        var sink = new ChainedAuditSink(store);

        var refused = Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.OpenAsync(CancellationToken.None).WaitAsync(ShortLimit * 10));

        long lines = await Database.Lines.CountDocumentsAsync(Filter.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain("Recovery wrote no line at")
                .And.Contain($"({typeof(TFailure).Name}: {reason}"));
            Assert.That(refused?.Message.Split('\n'), Has.Length.EqualTo(1), "the driver's stack trace came along");
            Assert.That(refused?.Message, Does.Not.Contain("within").And.Not.Contain("AuditLockTimeout"));
            Assert.That(refused?.Message, Does.Not.Contain($":{Database.Url.Password}@"));
            Assert.That(refused?.InnerException, Is.InstanceOf<TFailure>());
            Assert.That(lines, Is.EqualTo(1));
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>The real time the driver is given where it ends the wait, short so the test is.</summary>
    private static readonly TimeSpan ShortLimit = TimeSpan.FromSeconds(2);

    /// <summary>The real time a step that takes moments is given, well under the host's limit at its default.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The store's open ends once the limit has passed by the store's clock, refused as recovery that wrote nothing
    /// within it, with the lines as they were and the sink still taking calls.
    /// </summary>
    private async Task AssertTheOpenStopsWithinTheLimitAsync(MongoAuditStore store, HostLimits limits,
        FakeTimeProvider clock, long linesBefore)
    {
        var sink = new ChainedAuditSink(store);
        Task<int> open = sink.OpenAsync(CancellationToken.None);

        // The clock passes the limit only once the read is stalled on the network. The driver counts the same limit in
        // real seconds, far longer than the test waits, so only the host's limit can end the read.
        await _network!.HeldCommandArrived.WaitAsync(Patience);
        clock.Advance(limits.AuditLockTimeout);
        Task finished = await Task.WhenAny(open, Task.Delay(Patience));

        long lines = await Database.Lines.CountDocumentsAsync(Filter.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(finished, Is.SameAs(open), "the open was still waiting");
            Assert.That(open.Exception?.InnerException, Is.InstanceOf<AuditUnavailableException>());
            Assert.That(open.Exception?.InnerException?.Message,
                Does.Contain("Recovery wrote nothing").And.Contain("within 00:00:30"));
            Assert.That(lines, Is.EqualTo(linesBefore));
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>The test's database.</summary>
    private AuditDatabase Database => _database!;

    /// <summary>
    /// A store of this process on the test's database, on the shortest lease so another writer's open waits it out in
    /// seconds, with the gone writer's start already in its lines and the gone writer's document beside it.
    /// </summary>
    private async Task<MongoAuditStore> WithAGoneWritersStartAsync(string operation)
    {
        var options = Database.Options with { WriterLease = TimeSpan.FromSeconds(5) };
        var store = MongoAuditStore.Create(options, TimeProvider.System, new HostLimits());
        await PlaceAGoneWritersStartAsync(store, operation);
        return store;
    }

    /// <summary>
    /// A third writer's store on a clock that never moves, beside the gone writer, so only the driver can end a wait.
    /// </summary>
    private Task<MongoAuditStore> OnAStoppedClockBesideAGoneWriterAsync(HostLimits limits) =>
        BesideAGoneWriterAsync(limits, new FakeTimeProvider(DateTimeOffset.UtcNow));

    /// <summary>
    /// A third writer's store on this clock, the gone writer its only other writer, so an open waits out no live one's
    /// lease on a clock only the test moves.
    /// </summary>
    private async Task<MongoAuditStore> BesideAGoneWriterAsync(HostLimits limits, FakeTimeProvider clock)
    {
        MongoAuditStore third = ThirdWriter(limits, clock);
        await PlaceAGoneWritersStartAsync(third, "op-1");
        return third;
    }

    /// <summary>
    /// The gone writer's start, placed through a store, and its document, renewed an hour ago on a lease of seconds.
    /// </summary>
    private async Task PlaceAGoneWritersStartAsync(MongoAuditStore store, string operation)
    {
        await AnotherWritersStore.PlaceAsync(store, Gone, Start(operation));
        await Database.Writers.InsertOneAsync(new BsonDocument
        {
            { "_id", Gone },
            { RenewedAt, DateTime.UtcNow.AddHours(-1) },
            { LeaseMs, 5_000L },
            { Revoked, false }
        });
    }

    /// <summary>A writer of its own on the same database, reached through the second way to the server.</summary>
    private MongoAuditStore ThirdWriter() => ThirdWriter(new HostLimits(), TimeProvider.System);

    /// <summary>The same, on these limits counted by this clock.</summary>
    private MongoAuditStore ThirdWriter(HostLimits limits, TimeProvider clock) =>
        MongoAuditStore.Create(_network!.Through(Database.Url), clock, limits);

    /// <summary>The gone writer's document, as the admin reads it.</summary>
    private Task<BsonDocument> GoneWritersDocumentAsync() =>
        Database.Writers.Find(Filter.Eq("_id", Gone)).SingleAsync();
}
