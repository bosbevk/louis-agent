using MongoDB.Bson;
using MongoDB.Driver;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;
using static LouisAgent.Core.Audit.Mongo.Lines.AuditIndexes;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof;

/// <summary>
/// The store's own user, whose role allows finding and inserting lines and finding, inserting and updating writers,
/// and nothing else: it writes and reads what the store needs, makes the start check's two reads, and can't list
/// indexes, rewrite or delete a line, or make an index. Proved on MongoDB where its variable names a server, the role
/// and the user made in <c>admin</c> as the setup makes them and dropped after each test; it isn't proved on DocumentDB
/// here, and on Azure it is checked by hand before a host there writes.
/// </summary>
[Category("Integration")]
public class StoreUserProofTests
{
    /// <summary>The setting that names the MongoDB the tests run against.</summary>
    private const string Setting = "AUDIT_MONGO_TEST__URL";

    /// <summary>The server's word for a command the user's role doesn't allow.</summary>
    private const string Unauthorized = "Unauthorized";

    private MongoClient _client = null!;
    private IMongoDatabase _database = null!;
    private MongoClient? _userClient;
    private IMongoDatabase _asUser = null!;
    private StoreUser? _user;

    /// <summary>
    /// A database of the test's own with the setup's two collections and index, and the store's user signed in to it.
    /// </summary>
    [SetUp]
    public async Task SetUp()
    {
        string? url = Environment.GetEnvironmentVariable(Setting);
        Outside.Tool(!string.IsNullOrEmpty(url), $"{Setting} isn't set: the audit store's user isn't proved here");
        _client = new MongoClient(url);
        _database = _client.GetDatabase($"audit_proof_{Guid.NewGuid():N}");
        await LinesWithWriterIndexAsync(_database);
        await _database.CreateCollectionAsync(WritersCollection);
        string name = _database.DatabaseNamespace.DatabaseName;
        _user = await StoreUser.MakeAsync(_client, MongoUrl.Create(url), name, StoreUser.TheStoresPrivileges(name));
        _userClient = new MongoClient(_user.Url);
        _asUser = _userClient.GetDatabase(name);
    }

    /// <summary>Lets the user's client go, drops the user and its role, then the test's database.</summary>
    [TearDown]
    public async Task TearDown()
    {
        if (_client is null) return;
        _userClient?.Dispose();
        if (_user is not null) await _user.DropAsync();
        await _client.DropDatabaseAsync(_database.DatabaseNamespace.DatabaseName);
        _client.Dispose();
    }

    /// <summary>The store's user inserts a line and finds it.</summary>
    [Test]
    public async Task TheStoresUser_InsertsAndFindsALine()
    {
        IMongoCollection<BsonDocument> lines = _asUser.GetCollection<BsonDocument>(LinesCollection);

        await lines.InsertOneAsync(Line("a", 1));

        Assert.That(await lines.CountDocumentsAsync(Filter.Eq("_id", 1L)), Is.EqualTo(1));
    }

    /// <summary>The store's user makes its writer's document and renews it.</summary>
    [Test]
    public async Task TheStoresUser_MakesAndRenewsItsWriter()
    {
        IMongoCollection<BsonDocument> writers = _asUser.GetCollection<BsonDocument>(WritersCollection);
        await writers.InsertOneAsync(new BsonDocument { { "_id", "a" }, { LeaseMs, 30_000L }, { Revoked, false } });

        UpdateResult renewed = await writers.UpdateOneAsync(Filter.Eq("_id", "a"), Update.CurrentDate(RenewedAt));

        Assert.That(renewed.ModifiedCount, Is.EqualTo(1));
    }

    /// <summary>The store's user finds through the writer index by a find hinted at its name.</summary>
    [Test]
    public async Task TheStoresUser_FindsThroughTheWriterIndex_ByAHintedFind()
    {
        IMongoCollection<BsonDocument> lines = _asUser.GetCollection<BsonDocument>(LinesCollection);
        await lines.InsertOneAsync(Line("a", 1));

        List<BsonDocument> found = await FindThroughTheWriterIndexAsync(lines);

        Assert.That(found.Select(line => line["_id"].AsInt64), Is.EqualTo(new[] { 1L }));
    }

    /// <summary>The store's user sees the lines and the writers when it lists the collections by their names.</summary>
    [Test]
    public async Task TheStoresUser_SeesBothCollections_WhenItListsThem()
    {
        Assert.That(await ListTheCollectionsAsync(_asUser, [LinesCollection, WritersCollection]),
            Is.EquivalentTo(new[] { LinesCollection, WritersCollection }));
    }

    /// <summary>The store's user is refused the list of the lines' indexes, while it may insert a line.</summary>
    [Test]
    public async Task TheStoresUser_IsRefusedTheListOfIndexes()
    {
        IMongoCollection<BsonDocument> lines = _asUser.GetCollection<BsonDocument>(LinesCollection);
        await lines.InsertOneAsync(Line("a", 1));

        var refused = Assert.CatchAsync<MongoCommandException>(() => lines.Indexes.ListAsync());

        Assert.That(refused!.CodeName, Is.EqualTo(Unauthorized));
    }

    /// <summary>The store's user is refused a change to a line it wrote, and the line stays as it was.</summary>
    [Test]
    public async Task TheStoresUser_IsRefusedAChangeToALine()
    {
        IMongoCollection<BsonDocument> lines = _asUser.GetCollection<BsonDocument>(LinesCollection);
        await lines.InsertOneAsync(Line("a", 1));

        var refused = Assert.CatchAsync<MongoCommandException>(() =>
            lines.UpdateOneAsync(Filter.Eq("_id", 1L), Update.Set(Text, "rewritten")));

        Assert.That(refused!.CodeName, Is.EqualTo(Unauthorized));
        Assert.That(await AsAdminAsync(1), Is.EqualTo(Line("a", 1)));
    }

    /// <summary>The store's user is refused a delete of a line it wrote, and the line stays.</summary>
    [Test]
    public async Task TheStoresUser_IsRefusedADeleteOfALine()
    {
        IMongoCollection<BsonDocument> lines = _asUser.GetCollection<BsonDocument>(LinesCollection);
        await lines.InsertOneAsync(Line("a", 1));

        var refused = Assert.CatchAsync<MongoCommandException>(() => lines.DeleteOneAsync(Filter.Eq("_id", 1L)));

        Assert.That(refused!.CodeName, Is.EqualTo(Unauthorized));
        Assert.That(await AsAdminAsync(1), Is.EqualTo(Line("a", 1)));
    }

    /// <summary>The store's user is refused an index, which only the person's setup makes.</summary>
    [Test]
    public async Task TheStoresUser_IsRefusedAnIndex()
    {
        IMongoCollection<BsonDocument> lines = _asUser.GetCollection<BsonDocument>(LinesCollection);
        await lines.InsertOneAsync(Line("a", 1));
        var index = new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending(Text));

        var refused = Assert.CatchAsync<MongoCommandException>(() => lines.Indexes.CreateOneAsync(index));

        Assert.That(refused!.CodeName, Is.EqualTo(Unauthorized));
    }

    /// <summary>A line at a place in the chain, read as the admin who made the database.</summary>
    private async Task<BsonDocument> AsAdminAsync(long place) =>
        await _database.GetCollection<BsonDocument>(LinesCollection).Find(Filter.Eq("_id", place)).SingleAsync();
}
