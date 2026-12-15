using System.Text;
using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.Time.Testing;
using MongoDB.Bson;
using MongoDB.Driver;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;

/// <summary>
/// The MongoDB store on MongoDB and on DocumentDB, each where its variable names a server: one writer per collection
/// in a process, a start that refuses lines the setup didn't make, a place that names no secret, a claim stated once,
/// a line made again after another writer took its place, until the limit, and nothing after an end that doesn't read.
/// </summary>
[TestFixture("AUDIT_MONGO_TEST__URL")]
[TestFixture("AUDIT_DOCUMENTDB_TEST__URL")]
[Category("Integration")]
public class MongoAuditStoreTests(string setting)
{
    /// <summary>The writer another process would be, as the lines the test places name it.</summary>
    private const string Other = "other";

    /// <summary>The host's limits at their defaults, the wait for a line's place among them.</summary>
    private static readonly HostLimits Limits = new();

    private readonly List<AuditDatabase> _databases = [];

    /// <summary>Drops every database the test made, and forgets them before the next test.</summary>
    [TearDown]
    public async Task DropTheDatabases()
    {
        foreach (AuditDatabase database in _databases) await database.DropAsync();
        _databases.Clear();
    }

    /// <summary>Two stores on one collection share one writer, and a store on another collection has its own.</summary>
    [Test]
    public async Task TwoStoresOnOneCollection_ShareOneWriter_AndAnotherCollectionHasItsOwn()
    {
        AuditDatabase one = await SetUpAsync();
        AuditDatabase another = await SetUpAsync();

        MongoAuditStore first = Store(one), second = Store(one), elsewhere = Store(another);

        Assert.Multiple(() =>
        {
            Assert.That(second.Writer, Is.EqualTo(first.Writer));
            Assert.That(elsewhere.Writer, Is.Not.EqualTo(first.Writer));
        });
    }

    /// <summary>A database without the lines' collection stops the store, naming it and the setup.</summary>
    [Test]
    public void ADatabaseWithoutTheLines_StopsTheStore_NamingThemAndTheSetup()
    {
        AuditDatabase empty = Made(AuditDatabase.MakeEmpty(setting));

        var refused = Assert.Throws<InvalidOperationException>(() => Store(empty));

        Assert.That(refused?.Message, Does.Contain($"no collection {LinesCollection}").And.Contain(SetupOf(empty)));
    }

    /// <summary>Both collections without the writer index stop the store, naming the index and the setup.</summary>
    [Test]
    public async Task LinesWithoutTheWriterIndex_StopTheStore_NamingItAndTheSetup()
    {
        AuditDatabase bare = Made(AuditDatabase.MakeEmpty(setting));
        await bare.Database.CreateCollectionAsync(LinesCollection);
        await bare.Database.CreateCollectionAsync(WritersCollection);

        var refused = Assert.Throws<InvalidOperationException>(() => Store(bare));

        Assert.That(refused?.Message, Does.Contain("no index writer_1__id_1").And.Contain(SetupOf(bare)));
    }

    /// <summary>
    /// The store names its server, database and collection, and never the user or password it signs in as.
    /// </summary>
    [Test]
    public async Task TheStoresPlace_NamesItsServerDatabaseAndCollection_NeverItsUserOrPassword()
    {
        AuditDatabase database = await SetUpAsync();
        string servers = string.Join(',', database.Url.Servers);

        string where = Store(database).Where;

        Assert.Multiple(() =>
        {
            Assert.That(where, Is.EqualTo($"mongodb://{servers}/{database.Url.DatabaseName}/{LinesCollection}"));
            Assert.That(where, Does.Not.Contain(database.Url.Password));
        });
    }

    /// <summary>The store claims only that the database acknowledged each write.</summary>
    [Test]
    public async Task TheGuarantee_IsOnlyThatTheDatabaseAcknowledged() =>
        Assert.That(Store(await SetUpAsync()).Guarantee, Is.EqualTo(AuditGuarantee.Acknowledged));

    /// <summary>
    /// Two stores of one collection, opened, state their writer's claim once between them: a database store's, naming
    /// no file system and asserting only an acknowledged write.
    /// </summary>
    [Test]
    public async Task OpeningTwoStores_StatesTheWritersClaimOnce_AsADatabases()
    {
        AuditDatabase database = await SetUpAsync();
        MongoAuditStore store = Store(database);

        int ended = await new ChainedAuditSink(store).OpenAsync(CancellationToken.None);
        await new ChainedAuditSink(Store(database)).OpenAsync(CancellationToken.None);

        List<AuditEvent> records = await RecordsAsync(database);
        Assert.That(records, Has.Count.EqualTo(1));
        var claim = records[0] as AuditEvent.WriterClaim;
        Assert.Multiple(() =>
        {
            Assert.That(ended, Is.Zero);
            Assert.That(claim, Is.Not.Null, "the one line isn't a writer's claim");
            Assert.That(claim?.Writer, Is.EqualTo(store.Writer));
            Assert.That(claim?.Store, Is.EqualTo(AuditStoreKind.Mongo));
            Assert.That(claim?.FileSystem, Is.Null);
            Assert.That((claim?.DataAcknowledged, claim?.ReachesPersistentMedia, claim?.NewNamesDurable),
                Is.EqualTo((true, false, false)));
        });
    }

    /// <summary>
    /// A line whose place another writer took first, between the end's read and the insert, is made again after that
    /// writer's line.
    /// </summary>
    [Test]
    public async Task ALineWhosePlaceAnotherWriterTookFirst_IsMadeAgainAfterIt()
    {
        AuditDatabase database = await SetUpAsync();
        MongoAuditStore store = Store(database);
        bool placed = false;
        var raced = new RacedStore(store, end =>
        {
            if (placed) return;
            PlaceAnotherWritersLine(database, end);
            placed = true;
        });

        await new ChainedAuditSink(raced).WriteAsync(Record("op-1"), CancellationToken.None);

        List<BsonDocument> lines = await database.ReadLinesAsync();
        Assert.That(lines, Has.Count.EqualTo(2));
        AuditLine theirs = Read(lines[0]), ours = Read(lines[1]);
        Assert.Multiple(() =>
        {
            Assert.That(lines.Select(line => line[Writer].AsString), Is.EqualTo(new[] { Other, store.Writer }));
            Assert.That(ours.Envelope.Sequence, Is.EqualTo(2));
            Assert.That(ours.Envelope.Previous, Is.EqualTo(theirs.Envelope.Hash));
        });
    }

    /// <summary>
    /// A line whose place others keep taking until the limit passes is refused, naming the limit, with nothing of its
    /// own written, and the sink still takes calls.
    /// </summary>
    [Test]
    public async Task ALineWhosePlaceOthersKeepTaking_IsRefusedAtTheLimit_AndTheSinkStaysReady()
    {
        AuditDatabase database = await SetUpAsync();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        MongoAuditStore store = MongoAuditStore.Create(database.Options, clock, Limits);
        var sink = new ChainedAuditSink(new RacedStore(store, end =>
        {
            PlaceAnotherWritersLine(database, end);
            clock.Advance(Limits.AuditLockTimeout);
        }));

        var refused = Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(Record("op-1"), CancellationToken.None));

        List<BsonDocument> lines = await database.ReadLinesAsync();
        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain("Limits:Host:AuditLockTimeout"));
            Assert.That(lines.Select(line => line[Writer].AsString), Is.EqualTo(new[] { Other }));
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>An end that isn't a whole line is never written after, and the sink stops.</summary>
    [Test]
    public async Task AnEndThatIsntAWholeLine_IsNeverWrittenAfter()
    {
        AuditDatabase database = await SetUpAsync();
        var notALine = new BsonDocument { { "_id", 1L }, { Writer, Other }, { Text, "not a line" } };
        await database.Lines.InsertOneAsync(notALine);
        var sink = new ChainedAuditSink(Store(database));

        var failed = Assert.CatchAsync<AuditUnavailableException>(() =>
            sink.WriteAsync(Record("op-1"), CancellationToken.None));

        long count = await database.Lines.CountDocumentsAsync(Filter.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(failed?.Message, Does.Contain("number 1, isn't a whole audit line"));
            Assert.That(count, Is.EqualTo(1));
            Assert.That(sink.EnsureReady, Throws.InstanceOf<AuditUnavailableException>());
        });
    }

    /// <summary>A database of the test's own, set up, dropped after it.</summary>
    private async Task<AuditDatabase> SetUpAsync() => Made(await AuditDatabase.SetUpAsync(setting));

    /// <summary>Keeps a database the test made, so it is dropped after it.</summary>
    private AuditDatabase Made(AuditDatabase database)
    {
        _databases.Add(database);
        return database;
    }

    /// <summary>The store on a database, as the admin, with the system's clock and the default limits.</summary>
    private static MongoAuditStore Store(AuditDatabase database) =>
        MongoAuditStore.Create(database.Options, TimeProvider.System, Limits);

    /// <summary>The setup's command as a refusal names it, for the database and this build's format.</summary>
    private static string SetupOf(AuditDatabase database) =>
        $"mongosh \"<the admin's address>/{database.Url.DatabaseName}\" --eval \"var format='format-4'";

    /// <summary>A line another writer appends at the place after an end, as a process of its own would.</summary>
    private static void PlaceAnotherWritersLine(AuditDatabase database, ChainTip end)
    {
        AuditLine line = AuditEnvelope.Write(end, """{"kind":"other"}"""u8.ToArray());
        database.Lines.InsertOne(new BsonDocument
            { { "_id", line.Envelope.Sequence }, { Writer, Other }, { Text, Encoding.UTF8.GetString(line.Bytes) } });
    }

    /// <summary>A document's line, read strictly; a line that doesn't read fails the test.</summary>
    private static AuditLine Read(BsonDocument document)
    {
        if (!AuditEnvelope.TryRead(Encoding.UTF8.GetBytes(document[Text].AsString), out AuditLine? line, out _))
            Assert.Fail($"line {document["_id"]} doesn't read");
        return line!;
    }

    /// <summary>Every line's record in the database, in order; a record that doesn't read fails the test.</summary>
    private static async Task<List<AuditEvent>> RecordsAsync(AuditDatabase database)
    {
        List<AuditEvent> records = [];
        foreach (BsonDocument document in await database.ReadLinesAsync())
        {
            if (!AuditEventReader.TryRead(Read(document).RecordBytes, out AuditEvent? record, out string? reason))
                Assert.Fail($"line {document["_id"]}'s record doesn't read: {reason}");
            records.Add(record!);
        }

        return records;
    }

    /// <summary>A call's end, the same for every operation but its id.</summary>
    private static AuditEvent.ToolCall Record(string operation) => new(operation, "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended,
        AuditOutcome.Ran, "s-1", 1, "cli", AuditAttribution.Ungated, DateTimeOffset.UtcNow);

    /// <summary>A store whose every line, just before it is made, lets the test act as another writer would.</summary>
    private sealed class RacedStore(IAuditStore store, Action<ChainTip> beforeEachLine) : IAuditStore
    {
        /// <inheritdoc />
        public string Where => store.Where;

        /// <inheritdoc />
        public string Writer => store.Writer;

        /// <inheritdoc />
        public AuditGuarantee Guarantee => store.Guarantee;

        /// <inheritdoc />
        public Task AppendAsync(Func<ChainTip, AuditLine> lineAfter, CancellationToken cancellationToken) =>
            store.AppendAsync(end =>
            {
                beforeEachLine(end);
                return lineAfter(end);
            }, cancellationToken);

        /// <inheritdoc />
        public Task<int> OpenAsync(Func<AuditEvent, ChainTip, AuditLine> lineOf,
            CancellationToken cancellationToken) => store.OpenAsync(lineOf, cancellationToken);
    }
}
