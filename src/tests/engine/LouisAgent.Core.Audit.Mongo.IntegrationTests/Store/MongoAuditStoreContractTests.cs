using System.Text;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Testing.Audit;
using MongoDB.Bson;
using MongoDB.Driver;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;

/// <summary>
/// The MongoDB store keeps every store's promise as it appends and opens, on MongoDB and on DocumentDB, each where its
/// variable names a server, in a database of each test's own set up as the person's setup makes it; another writer is
/// gone, alive or untold by its document in the writers' collection.
/// </summary>
[TestFixture("AUDIT_MONGO_TEST_URL")]
[TestFixture("AUDIT_DOCUMENTDB_TEST_URL")]
[Category("Integration")]
public class MongoAuditStoreContractTests(string setting) : AuditStoreContract
{
    private AuditDatabase? _database;

    /// <summary>A database of the test's own, set up.</summary>
    [SetUp]
    public async Task SetUpTheDatabase() => _database = await AuditDatabase.SetUpAsync(setting);

    /// <summary>Drops the test's database.</summary>
    [TearDown]
    public async Task DropTheDatabase()
    {
        if (_database is not null) await _database.DropAsync();
    }

    /// <inheritdoc />
    protected override IAuditStore OpenStore() =>
        MongoAuditStore.Create(_database!.Options, TimeProvider.System, new HostLimits());

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<byte[]>> ReadLinesAsync()
    {
        List<BsonDocument> lines = await _database!.ReadLinesAsync();
        return lines.Select(line => Encoding.UTF8.GetBytes(line[Text].AsString)).ToList();
    }

    /// <inheritdoc />
    protected override Task<IDisposable> TakeTheTurnAsync() =>
        ((MongoAuditStore)OpenStore()).ProcessWriter.Gate.EnterAsync(CancellationToken.None);

    /// <summary>The writer's document, renewed an hour ago on a lease of seconds, and not yet revoked.</summary>
    protected override Task MakeGoneAsync(string writer) => _database!.Writers.InsertOneAsync(new BsonDocument
        { { "_id", writer }, { RenewedAt, DateTime.UtcNow.AddHours(-1) }, { LeaseMs, 5_000L }, { Revoked, false } });

    /// <summary>The writer's document, renewed now by the server's clock on a lease of ten minutes.</summary>
    protected override Task KeepAliveAsync(string writer) => _database!.Writers.UpdateOneAsync(Filter.Eq("_id", writer),
        Update.CurrentDate(RenewedAt).Set(LeaseMs, 600_000L).Set(Revoked, false), new UpdateOptions { IsUpsert = true });

    /// <summary>The writer's document, its renewal not a date, so it can't be read as a lease.</summary>
    protected override Task MakeUntellableAsync(string writer) => _database!.Writers.InsertOneAsync(new BsonDocument
        { { "_id", writer }, { RenewedAt, "not a date" }, { LeaseMs, 5_000L }, { Revoked, false } });
}
