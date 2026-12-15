using System.Text;
using LouisAgent.Core.Audit.Integrity;
using MongoDB.Bson;
using MongoDB.Driver;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;
using static LouisAgent.Core.Audit.Mongo.Lines.AuditIndexes;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof;

/// <summary>
/// What the audit record's MongoDB store needs from the driver and the server, proved on MongoDB and on DocumentDB
/// where its variable names a server, as the admin on a database of each test's own: a line's place as its
/// <c>_id</c>, a journaled write, a line's exact bytes, the server's clock, a lease judged by it, the reads the store
/// makes, and the start check's two reads. A find hinted at an index that isn't there is refused with code 2,
/// <c>BadValue</c>, on both: MongoDB says "hint provided does not correspond to an existing index", DocumentDB "index
/// specified by index hint is not found".
/// </summary>
[TestFixture("AUDIT_MONGO_TEST__URL")]
[TestFixture("AUDIT_DOCUMENTDB_TEST__URL")]
[Category("Integration")]
public class DriverProofTests(string setting)
{
    /// <summary>The code the server gives a query whose hint names no index.</summary>
    private const int BadValue = 2;

    private MongoClient _client = null!;
    private IMongoDatabase _database = null!;

    /// <summary>The admin's client on the server, and a database of the test's own on it.</summary>
    [SetUp]
    public void SetUp()
    {
        string? url = Environment.GetEnvironmentVariable(setting);
        Outside.Tool(!string.IsNullOrEmpty(url),
            $"{setting} isn't set: the audit store's driver isn't proved on it here");
        _client = new MongoClient(url);
        _database = _client.GetDatabase($"audit_proof_{Guid.NewGuid():N}");
    }

    /// <summary>Drops the test's database, and lets the client go.</summary>
    [TearDown]
    public async Task TearDown()
    {
        if (_client is null) return;
        await _client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);
        _client.Dispose();
    }

    /// <summary>
    /// A second line at a place already taken is refused as a duplicate key, by the index every collection has on
    /// <c>_id</c>.
    /// </summary>
    [Test]
    public async Task ASecondLineAtATakenPlace_IsRefusedAsADuplicateKey()
    {
        IMongoCollection<BsonDocument> lines = _database.GetCollection<BsonDocument>(LinesCollection);
        await lines.InsertOneAsync(Line("a", 1));

        var refused = Assert.ThrowsAsync<MongoWriteException>(() => lines.InsertOneAsync(Line("b", 1)));

        Assert.That(refused!.WriteError.Category, Is.EqualTo(ServerErrorCategory.DuplicateKey));
        Assert.That(await lines.CountDocumentsAsync(Filter.Empty), Is.EqualTo(1));
    }

    /// <summary>An insert under a majority, journaled write concern with a time limit is acknowledged.</summary>
    [Test]
    public async Task AnInsert_UnderAMajorityJournaledConcernWithATimeLimit_IsAcknowledged()
    {
        WriteConcern concern = WriteConcern.WMajority.With(journal: true, wTimeout: TimeSpan.FromSeconds(5));
        IMongoCollection<BsonDocument> lines =
            _database.GetCollection<BsonDocument>(LinesCollection).WithWriteConcern(concern);

        BulkWriteResult<BsonDocument> written =
            await lines.BulkWriteAsync([new InsertOneModel<BsonDocument>(Line("a", 1))]);

        Assert.That(written.IsAcknowledged, Is.True);
        Assert.That(written.InsertedCount, Is.EqualTo(1));
    }

    /// <summary>
    /// A line the envelope wrote, its record holding text beyond ASCII, a raw line separator and JSON's escapes, comes
    /// back as the same bytes, so its hash still holds.
    /// </summary>
    [Test]
    public async Task ALinesExactBytes_ComeBackByteForByte()
    {
        char separator = (char)0x2028;
        string escapedSeparator = $"\\u{0x2028:x4}", escapedAcute = $"\\u{0xE9:x4}", escapedControl = $"\\u{0x1:x4}";
        string text = $"Zoë · 日本語 · 🙂 · {separator} ·";
        string escaped = $$"""\"q\" \\ \/ \n \t {{escapedControl}} {{escapedSeparator}} {{escapedAcute}}""";
        string record = $$"""{"text":"{{text}}","escaped":"{{escaped}}"}""";
        AuditLine line = AuditEnvelope.Write(ChainTip.Start, Encoding.UTF8.GetBytes(record));
        IMongoCollection<BsonDocument> lines = _database.GetCollection<BsonDocument>(LinesCollection);
        await lines.InsertOneAsync(new BsonDocument { { "_id", 1L }, { Text, Encoding.UTF8.GetString(line.Bytes) } });

        BsonDocument kept = await lines.Find(Filter.Eq("_id", 1L)).SingleAsync();
        byte[] back = Encoding.UTF8.GetBytes(kept[Text].AsString);

        Assert.That(back, Is.EqualTo(line.Bytes));
        Assert.That(AuditEnvelope.TryRead(back, out AuditLine? read, out _), Is.True);
        Assert.That(read!.Envelope.Hash, Is.EqualTo(line.Envelope.Hash));
    }

    /// <summary>A renewal's <c>$currentDate</c> sets the time by the same server clock <c>$$NOW</c> reads.</summary>
    [Test]
    public async Task ARenewal_SetsItsTime_ByTheServersClock()
    {
        IMongoCollection<BsonDocument> writers = _database.GetCollection<BsonDocument>(WritersCollection);
        await writers.InsertOneAsync(new BsonDocument { { "_id", "a" }, { Revoked, false } });
        DateTime before = await ServerNowAsync(writers);

        await writers.UpdateOneAsync(Filter.Eq("_id", "a"), Update.CurrentDate(RenewedAt));

        DateTime after = await ServerNowAsync(writers);
        BsonDocument writer = await writers.Find(Filter.Eq("_id", "a")).SingleAsync();
        Assert.That(writer[RenewedAt].ToUniversalTime(), Is.InRange(before, after));
    }

    /// <summary>
    /// A revocation filtered on the renewal plus the lease being before <c>$$NOW</c> matches a writer whose lease
    /// ended, and leaves a live one.
    /// </summary>
    [Test]
    public async Task ARevocationByTheServersClock_MatchesAnEndedLease_AndNotALiveOne()
    {
        IMongoCollection<BsonDocument> writers = _database.GetCollection<BsonDocument>(WritersCollection);
        await writers.InsertManyAsync([
            new BsonDocument
            {
                { "_id", "ended" }, { RenewedAt, DateTime.UtcNow.AddHours(-1) }, { LeaseMs, 30_000L },
                { Revoked, false }
            },
            new BsonDocument { { "_id", "live" }, { LeaseMs, 600_000L }, { Revoked, false } }
        ]);
        await writers.UpdateOneAsync(Filter.Eq("_id", "live"), Update.CurrentDate(RenewedAt));
        var leaseEnd = new BsonDocument("$add", new BsonArray { $"${RenewedAt}", $"${LeaseMs}" });
        var beforeNow = new BsonDocument("$lt", new BsonArray { leaseEnd, "$$NOW" });
        var ended = new BsonDocument { { Revoked, false }, { "$expr", beforeNow } };

        UpdateResult revoked = await writers.UpdateManyAsync(ended, Update.Set(Revoked, true));

        Assert.That(revoked.ModifiedCount, Is.EqualTo(1));
        Assert.That((await writers.Find(Filter.Eq("_id", "ended")).SingleAsync())[Revoked].AsBoolean, Is.True);
        Assert.That((await writers.Find(Filter.Eq("_id", "live")).SingleAsync())[Revoked].AsBoolean, Is.False);
    }

    /// <summary>A majority read of the line with the highest place gives the chain's end.</summary>
    [Test]
    public async Task AMajorityReadByHighestPlace_GivesTheEnd()
    {
        IMongoCollection<BsonDocument> lines = await LinesOfTwoWritersAsync();

        BsonDocument end = await lines.WithReadConcern(ReadConcern.Majority).Find(Filter.Empty)
            .Sort(Sort.Descending("_id")).Limit(1).SingleAsync();

        Assert.That(end["_id"].AsInt64, Is.EqualTo(6));
    }

    /// <summary>A majority read through the writer index gives one writer's lines, in order.</summary>
    [Test]
    public async Task AMajorityReadThroughTheWriterIndex_GivesOneWritersLines_InOrder()
    {
        IMongoCollection<BsonDocument> lines = await LinesOfTwoWritersAsync();

        List<BsonDocument> written = await lines.WithReadConcern(ReadConcern.Majority)
            .Find(Filter.Eq(Writer, "a"), new FindOptions { Hint = WriterIndex }).Sort(Sort.Ascending("_id"))
            .ToListAsync();

        Assert.That(written.Select(line => line["_id"].AsInt64), Is.EqualTo(new[] { 1L, 3L, 5L }));
    }

    /// <summary>A find hinted at the writer index by its name finds through it when the setup made it.</summary>
    [Test]
    public async Task AFindHintedAtTheWriterIndex_FindsThroughIt_WhenItIsThere()
    {
        IMongoCollection<BsonDocument> lines = await LinesWithWriterIndexAsync(_database);
        await lines.InsertOneAsync(Line("a", 1));

        List<BsonDocument> found = await FindThroughTheWriterIndexAsync(lines);

        Assert.That(found.Select(line => line["_id"].AsInt64), Is.EqualTo(new[] { 1L }));
    }

    /// <summary>A find hinted at the writer index on lines without it is refused as a bad value, code 2.</summary>
    [Test]
    public async Task AFindHintedAtTheWriterIndex_IsRefusedAsABadValue_WhenItIsMissing()
    {
        IMongoCollection<BsonDocument> lines = _database.GetCollection<BsonDocument>(LinesCollection);
        await lines.InsertOneAsync(Line("a", 1));

        var refused = Assert.CatchAsync<MongoCommandException>(() => FindThroughTheWriterIndexAsync(lines));

        Assert.That(refused!.Code, Is.EqualTo(BadValue));
        Assert.That(refused.CodeName, Is.EqualTo(nameof(BadValue)));
    }

    /// <summary>
    /// A find hinted at the writer index of lines that don't exist finds nothing and isn't refused, so the start
    /// check must ask for the collection by name first.
    /// </summary>
    [Test]
    public async Task AFindHintedAtTheWriterIndex_FindsNothing_WhenTheLinesAreMissing()
    {
        List<BsonDocument> found =
            await FindThroughTheWriterIndexAsync(_database.GetCollection<BsonDocument>(LinesCollection));

        Assert.That(found, Is.Empty);
    }

    /// <summary>Listing the collections by the two names names the lines when only they are there.</summary>
    [Test]
    public async Task ListingTheCollections_NamesTheLines_WhenOnlyTheyAreThere()
    {
        await LinesWithWriterIndexAsync(_database);

        Assert.That(await ListTheCollectionsAsync(_database, [LinesCollection, WritersCollection]),
            Is.EqualTo(new[] { LinesCollection }));
    }

    /// <summary>Listing the collections by the two names names the writers' when the lines are missing.</summary>
    [Test]
    public async Task ListingTheCollections_NamesTheWriters_WhenTheLinesAreMissing()
    {
        await _database.GetCollection<BsonDocument>(WritersCollection).InsertOneAsync(new BsonDocument("_id", "a"));

        Assert.That(await ListTheCollectionsAsync(_database, [LinesCollection, WritersCollection]),
            Is.EqualTo(new[] { WritersCollection }));
    }

    /// <summary>Six lines of two writers, taking turns, inserted out of order, with the writer index.</summary>
    private async Task<IMongoCollection<BsonDocument>> LinesOfTwoWritersAsync()
    {
        IMongoCollection<BsonDocument> lines = await LinesWithWriterIndexAsync(_database);
        await lines.InsertManyAsync(
            [Line("b", 4), Line("a", 1), Line("b", 6), Line("a", 5), Line("b", 2), Line("a", 3)]);
        return lines;
    }

    /// <summary>The server's own time, as <c>$$NOW</c> gives it to a query.</summary>
    private static async Task<DateTime> ServerNowAsync(IMongoCollection<BsonDocument> collection)
    {
        BsonDocument now = await collection.Aggregate().Limit(1)
            .Project(new BsonDocument { { "_id", 0 }, { "now", "$$NOW" } }).SingleAsync();
        return now["now"].ToUniversalTime();
    }
}
