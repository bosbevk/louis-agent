using LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using MongoDB.Bson;
using MongoDB.Driver;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;

/// <summary>
/// The store signed in as a user of its own: one that may only find and insert lines appends, and one that may not
/// find them is refused by the server itself, never taken for a missing setup. On MongoDB only, where its variable
/// names a server: DocumentDB Local stores no collection-scoped privilege.
/// </summary>
[Category("Integration")]
public class MongoAuditStoreUserTests
{
    /// <summary>The setting that names the MongoDB the tests run against.</summary>
    private const string Setting = "AUDIT_MONGO_TEST__URL";

    private AuditDatabase? _database;
    private StoreUser? _user;

    /// <summary>A database of the test's own, set up as the person's setup makes it.</summary>
    [SetUp]
    public async Task SetUpTheDatabase() => _database = await AuditDatabase.SetUpAsync(Setting);

    /// <summary>Drops the test's user, its role and its database.</summary>
    [TearDown]
    public async Task DropTheUserAndTheDatabase()
    {
        if (_user is not null) await _user.DropAsync();
        if (_database is not null) await _database.DropAsync();
    }

    /// <summary>The store signed in as a user that may only find and insert lines appends its lines.</summary>
    [Test]
    public async Task AsAUserThatMayOnlyFindAndInsertLines_TheStoreAppends()
    {
        MongoAuditStore store = await AsUserAsync(StoreUser.TheStoresPrivileges(_database!.Url.DatabaseName));
        var sink = new ChainedAuditSink(store);

        await sink.WriteAsync(Record("op-1"), CancellationToken.None);
        await sink.WriteAsync(Record("op-2"), CancellationToken.None);

        List<BsonDocument> lines = await _database.ReadLinesAsync();
        Assert.That(lines.Select(line => line["_id"].AsInt64), Is.EqualTo(new long[] { 1, 2 }));
    }

    /// <summary>
    /// A user that may insert lines but not find them, its writers' rights whole, is refused by the server when the
    /// store starts, and the refusal is the server's own, never one that says the setup didn't run.
    /// </summary>
    [Test]
    public void AUserThatMayNotFindTheLines_IsRefusedByTheServer_NotTakenForAMissingSetup()
    {
        string name = _database!.Url.DatabaseName;
        BsonArray privileges =
        [
            StoreUser.Privilege(name, LinesCollection, "insert"),
            StoreUser.Privilege(name, WritersCollection, "find", "insert", "update")
        ];

        var refused = Assert.CatchAsync<MongoCommandException>(() => AsUserAsync(privileges));

        Assert.That(refused?.CodeName, Is.EqualTo("Unauthorized"));
    }

    /// <summary>
    /// A database whose setup made the lines but not the writers' collection stops the store's user at the start,
    /// naming the writers' collection and the setup's command, with no writer's document made.
    /// </summary>
    [Test]
    public async Task WithoutTheWritersCollection_TheStoresUserIsStopped_NamingIt()
    {
        await _database!.Database.DropCollectionAsync(WritersCollection);

        var refused = Assert.CatchAsync<InvalidOperationException>(() =>
            AsUserAsync(StoreUser.TheStoresPrivileges(_database.Url.DatabaseName)));

        long writers = await _database.Writers.CountDocumentsAsync(Filter.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain($"no collection {WritersCollection}").And.Contain("mongosh"));
            Assert.That(writers, Is.Zero);
        });
    }

    /// <summary>
    /// The store on the test's database, signed in as a user of its own holding these privileges alone.
    /// </summary>
    private async Task<MongoAuditStore> AsUserAsync(BsonArray privileges)
    {
        string? server = Environment.GetEnvironmentVariable(Setting);
        _user = await StoreUser.MakeAsync(_database!.Client, MongoUrl.Create(server), _database.Url.DatabaseName,
            privileges);
        var options = new MongoAuditOptions { Url = _user.Url.ToString() };
        return MongoAuditStore.Create(options, TimeProvider.System, new HostLimits());
    }

    /// <summary>A call's end, the same for every operation but its id.</summary>
    private static AuditEvent.ToolCall Record(string operation) => new(operation, "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended,
        AuditOutcome.Ran, "s-1", 1, "cli", AuditAttribution.Ungated, DateTimeOffset.UtcNow);
}
