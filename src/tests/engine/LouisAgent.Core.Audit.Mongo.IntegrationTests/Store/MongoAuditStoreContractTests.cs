using System.Text;
using LouisAgent.Core.Audit.Mongo.Writers;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Testing.Audit;
using MongoDB.Bson;
using static LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof.AuditCollections;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;

/// <summary>
/// The MongoDB store keeps every store's promise as it appends, on MongoDB and on DocumentDB, each where its variable
/// names a server, in a database of each test's own set up as the person's setup makes it.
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
        MongoAuditWriter.For(OpenStore().Where).Gate.EnterAsync(CancellationToken.None);
}
