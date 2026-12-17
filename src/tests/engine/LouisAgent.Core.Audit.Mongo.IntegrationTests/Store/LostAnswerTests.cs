using System.Text;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.Time.Testing;
using MongoDB.Bson;
using MongoDB.Driver;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;

/// <summary>
/// An insert whose outcome the store can't know, on MongoDB and on DocumentDB, each where its variable names a server:
/// the store reads the place it tried back and keeps the line once, whether the insert or its answer was lost or the
/// answer was a write-concern timeout, makes it again after another writer's line, and stops the record only when it
/// can't read the place back in time.
/// </summary>
[TestFixture("AUDIT_MONGO_TEST__URL")]
[TestFixture("AUDIT_DOCUMENTDB_TEST__URL")]
[Category("Integration")]
public class LostAnswerTests(string setting)
{
    /// <summary>The writer another process would be, as the line the test places names it.</summary>
    private const string Other = "other";

    private AuditDatabase? _database;
    private FaultyNetwork? _network;

    /// <summary>A database of the test's own, set up, and a network to its server the test can fail.</summary>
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

    /// <summary>An insert that landed, its answer lost, is one line, counted as written; the sink is ready.</summary>
    [Test]
    public async Task AnInsertThatLanded_ItsAnswerLost_IsOneLine_CountedAsWritten()
    {
        ChainedAuditSink sink = Sink(new HostLimits());
        Network.LoseTheNextAnswer();

        Assert.That(() => sink.WriteAsync(Record("op-1"), CancellationToken.None), Throws.Nothing);

        await AssertOneLineOfOursAsync(sink);
    }

    /// <summary>
    /// An address that asks for the driver's retried writes still has a lost answer read back by the store, as one
    /// line, since a retry would hide the loss from it.
    /// </summary>
    [Test]
    public async Task AnAddressAskingForRetriedWrites_StillHasALostAnswerReadBack_AsOneLine()
    {
        var retrying = new MongoUrlBuilder(Database.Url.ToString()) { RetryWrites = true };
        var store = MongoAuditStore.Create(Network.Through(retrying.ToMongoUrl()), TimeProvider.System,
            new HostLimits());
        var sink = new ChainedAuditSink(store);
        Network.LoseTheNextAnswer();

        Assert.That(() => sink.WriteAsync(Record("op-1"), CancellationToken.None), Throws.Nothing);

        await AssertOneLineOfOursAsync(sink);
    }

    /// <summary>An insert that never reached the server is inserted again, once, at the same place.</summary>
    [Test]
    public async Task AnInsertThatNeverLanded_IsInsertedOnce()
    {
        ChainedAuditSink sink = Sink(new HostLimits());
        Network.LoseTheNextInsert(() => { });

        Assert.That(() => sink.WriteAsync(Record("op-1"), CancellationToken.None), Throws.Nothing);

        await AssertOneLineOfOursAsync(sink);
    }

    /// <summary>A write-concern timeout whose write landed is one line, counted as written.</summary>
    [Test]
    public async Task AWriteConcernTimeoutWhoseWriteLanded_IsOneLine_CountedAsWritten()
    {
        ChainedAuditSink sink = Sink(new HostLimits());
        Network.TimeOutTheNextWriteConcern();

        Assert.That(() => sink.WriteAsync(Record("op-1"), CancellationToken.None), Throws.Nothing);

        await AssertOneLineOfOursAsync(sink);
    }

    /// <summary>
    /// An insert lost while another writer took its place is made again after that writer's line, chained to it.
    /// </summary>
    [Test]
    public async Task AnInsertLostWhileAnotherWriterTookItsPlace_IsMadeAgainAfterTheirLine()
    {
        ChainedAuditSink sink = Sink(new HostLimits());
        Network.LoseTheNextInsert(() => PlaceAnotherWritersLine(Database));

        Assert.That(() => sink.WriteAsync(Record("op-1"), CancellationToken.None), Throws.Nothing);

        List<BsonDocument> lines = await Database.ReadLinesAsync();
        Assert.That(lines, Has.Count.EqualTo(2));
        AuditLine theirs = Read(lines[0]), ours = Read(lines[1]);
        Assert.Multiple(() =>
        {
            Assert.That(lines[0][Writer].AsString, Is.EqualTo(Other));
            Assert.That(ours.Envelope.Sequence, Is.EqualTo(2));
            Assert.That(ours.Envelope.Previous, Is.EqualTo(theirs.Envelope.Hash));
        });
    }

    /// <summary>
    /// An insert whose answer is lost, its place out of reach until the limit passes, stops the record, saying the
    /// line couldn't be read back.
    /// </summary>
    [Test]
    public void AnInsertWhosePlaceCantBeReadBackInTime_StopsTheRecord()
    {
        var limits = new HostLimits { AuditLockTimeout = TimeSpan.FromSeconds(2) };
        ChainedAuditSink sink = Sink(limits);
        Network.GoAwayAfterTheNextInsert();

        var stopped = Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(Record("op-1"), CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(stopped?.Message, Does.Contain("couldn't be read back, within 00:00:02"));
            Assert.That(sink.EnsureReady, Throws.InstanceOf<AuditUnavailableException>());
        });
    }

    /// <summary>
    /// An insert whose answer is lost, its place read empty until the limit passes, stops the record, since the line
    /// may still land; released, it lands at its place, alone, and the chain has no fork.
    /// </summary>
    [Test]
    public async Task AnInsertNotFoundAtItsPlaceWithinTheLimit_StopsTheRecord_AndLandsAloneWhenReleased()
    {
        ChainedAuditSink sink = Sink(new HostLimits { AuditLockTimeout = TimeSpan.FromSeconds(2) });
        Network.HoldTheLineInsertsUntilReleased();

        var stopped = Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(Record("op-1"), CancellationToken.None));
        Network.Release();
        List<BsonDocument> lines = await LinesOnceTheyLandAsync();

        Assert.Multiple(() =>
        {
            Assert.That(stopped?.Message, Does.Contain("wasn't found at its place, or couldn't be read back"));
            Assert.That(sink.EnsureReady, Throws.InstanceOf<AuditUnavailableException>());
            Assert.That(lines.Select(line => line["_id"].ToInt64()), Is.EqualTo(new[] { 1L }));
            Assert.That(Encoding.UTF8.GetString(Read(lines[0]).RecordBytes), Does.Contain("\"operation\":\"op-1\""));
        });
    }

    /// <summary>
    /// A read of the record's end the server never answers refuses the line within the limit, before any insert, and
    /// the sink still takes calls.
    /// </summary>
    [Test]
    public async Task AReadOfTheEndTheServerNeverAnswers_RefusesTheLineWithinTheLimit_BeforeAnyInsert()
    {
        var limits = new HostLimits { AuditLockTimeout = TimeSpan.FromSeconds(2) };
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        ChainedAuditSink sink = Sink(limits, clock);
        Network.StallTheNextFind(LinesCollection);

        Task write = sink.WriteAsync(Record("op-1"), CancellationToken.None);

        // The host's limit is passed by its own clock only once the read is stalled on the network, long before the
        // driver's own socket limit of two real seconds, so the host's limit always ends the wait first.
        await Network.HeldCommandArrived.WaitAsync(TimeSpan.FromSeconds(10));
        clock.Advance(limits.AuditLockTimeout);
        Task finished = await Task.WhenAny(write, Task.Delay(limits.AuditLockTimeout * 5));

        long lines = await Database.Lines.CountDocumentsAsync(Filter.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(finished, Is.SameAs(write), "the write was still waiting");
            Assert.That(write.Exception?.InnerException?.Message,
                Does.Contain("found no place at the record's end within 00:00:02"));
            Assert.That(lines, Is.Zero);
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>
    /// When the driver gives up on a stalled read of the end before the host's limit does, the line is refused with the
    /// driver's reason, never the host's limit, nothing is written, and the next line goes in once the server answers
    /// again.
    /// </summary>
    [Test]
    public async Task EveryReadOfTheEndStalled_TheDriverGivingUpFirst_RefusesTheLine_AndTheNextOneGoesIn()
    {
        var limits = new HostLimits { AuditLockTimeout = TimeSpan.FromSeconds(2) };
        ChainedAuditSink sink = Sink(limits, StoppedClock());
        Network.StallEveryFind(LinesCollection);

        var refused = Assert.CatchAsync<AuditUnavailableException>(() => WriteWithinReasonAsync(sink, "op-1"));

        long lines = await Database.Lines.CountDocumentsAsync(Filter.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain("wasn't written: the line at its end couldn't be read")
                .And.Contain("An exception occurred while"));
            Assert.That(refused?.Message, Does.Not.Contain("within").And.Not.Contain("AuditLockTimeout"));
            Assert.That(refused?.InnerException, Is.InstanceOf<MongoConnectionException>());
            Assert.That(lines, Is.Zero);
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });

        Network.LetTheFindsThrough();
        Assert.That(() => WriteWithinReasonAsync(sink, "op-1"), Throws.Nothing);
        await AssertOneLineOfOursAsync(sink);
    }

    /// <summary>
    /// A dropped connection at every read of the end refuses the line with the driver's reason, never as a wait that
    /// ran out and never with the address's password, and the sink still takes calls.
    /// </summary>
    [Test]
    public async Task EveryReadOfTheEndCut_RefusesTheLineWithItsReason_AndTheSinkStaysReady()
    {
        ChainedAuditSink sink = Sink(new HostLimits(), StoppedClock());
        Network.CutEveryFind(LinesCollection);

        var refused = Assert.CatchAsync<AuditUnavailableException>(() => WriteWithinReasonAsync(sink, "op-1"));

        long lines = await Database.Lines.CountDocumentsAsync(Filter.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain("wasn't written: the line at its end couldn't be read")
                .And.Contain("An exception occurred while"));
            Assert.That(refused?.Message, Does.Not.Contain("within").And.Not.Contain("AuditLockTimeout"));
            Assert.That(refused?.Message, Does.Not.Contain($":{Database.Url.Password}@"));
            Assert.That(refused?.InnerException, Is.InstanceOf<MongoConnectionException>());
            Assert.That(lines, Is.Zero);
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>
    /// An insert whose answer is held past the host's limit counts as lost, never waited on, and since the line may be
    /// in, the record stops.
    /// </summary>
    [Test]
    public async Task AnAnswerHeldPastTheLimit_CountsAsLost_AndTheRecordStops()
    {
        var limits = new HostLimits { AuditLockTimeout = TimeSpan.FromSeconds(2) };
        ChainedAuditSink sink = Sink(limits);
        Network.HoldTheNextAnswer();

        Task write = sink.WriteAsync(Record("op-1"), CancellationToken.None);
        Task finished = await Task.WhenAny(write, Task.Delay(limits.AuditLockTimeout * 5));

        Assert.Multiple(() =>
        {
            Assert.That(finished, Is.SameAs(write), "the write was still waiting");
            Assert.That(write.Exception?.InnerException?.Message, Does.Contain("may or may not hold line 1"));
            Assert.That(sink.EnsureReady, Throws.InstanceOf<AuditUnavailableException>());
        });
    }

    /// <summary>
    /// The database's lines once at least one has landed, read again for a few seconds until one has.
    /// </summary>
    private async Task<List<BsonDocument>> LinesOnceTheyLandAsync()
    {
        for (int tries = 0; tries < 50; tries++)
        {
            List<BsonDocument> lines = await Database.ReadLinesAsync();
            if (lines.Count > 0) return lines;
            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        return await Database.ReadLinesAsync();
    }

    /// <summary>The test's database.</summary>
    private AuditDatabase Database => _database!;

    /// <summary>The network between the store and the server.</summary>
    private FaultyNetwork Network => _network!;

    /// <summary>The record over a store on the test's database through the faulty network.</summary>
    private ChainedAuditSink Sink(HostLimits limits) => Sink(limits, TimeProvider.System);

    /// <summary>The same, its limits counted by this clock.</summary>
    private ChainedAuditSink Sink(HostLimits limits, TimeProvider clock) =>
        new(MongoAuditStore.Create(Network.Through(Database.Url), clock, limits));

    /// <summary>A clock that never moves, so the store's own limit never ends a wait and only the driver can.</summary>
    private static FakeTimeProvider StoppedClock() => new(DateTimeOffset.UtcNow);

    /// <summary>
    /// Writes an operation's record, failing the test rather than hanging it if nothing ends the wait.
    /// </summary>
    private static Task WriteWithinReasonAsync(ChainedAuditSink sink, string operation) =>
        sink.WriteAsync(Record(operation), CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(20));

    /// <summary>The collection holds one line, the store's record, and the sink still takes calls.</summary>
    private async Task AssertOneLineOfOursAsync(ChainedAuditSink sink)
    {
        List<BsonDocument> lines = await Database.ReadLinesAsync();
        Assert.That(lines, Has.Count.EqualTo(1));
        AuditLine line = Read(lines[0]);
        Assert.Multiple(() =>
        {
            Assert.That(line.Envelope.Sequence, Is.EqualTo(1));
            Assert.That(Encoding.UTF8.GetString(line.RecordBytes), Does.Contain("\"operation\":\"op-1\""));
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>A line another writer appends at the chain's first place, as a process of its own would.</summary>
    private static void PlaceAnotherWritersLine(AuditDatabase database)
    {
        AuditLine line = AuditEnvelope.Write(ChainTip.Start, """{"kind":"other"}"""u8.ToArray());
        var theirs = new BsonDocument
        {
            { "_id", line.Envelope.Sequence },
            { Writer, Other },
            { Text, Encoding.UTF8.GetString(line.Bytes) },
        };
        database.Lines.InsertOne(theirs);
    }

    /// <summary>A document's line, read strictly; a line that doesn't read fails the test.</summary>
    private static AuditLine Read(BsonDocument document)
    {
        if (!AuditEnvelope.TryRead(Encoding.UTF8.GetBytes(document[Text].AsString), out AuditLine? line, out _))
            Assert.Fail($"line {document["_id"]} doesn't read");
        return line!;
    }

    /// <summary>A call's end, the same for every operation but its id.</summary>
    private static AuditEvent.ToolCall Record(string operation) => new(operation, "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended,
        AuditOutcome.Ran, "s-1", 1, "cli", AuditAttribution.Ungated, DateTimeOffset.UtcNow);
}
