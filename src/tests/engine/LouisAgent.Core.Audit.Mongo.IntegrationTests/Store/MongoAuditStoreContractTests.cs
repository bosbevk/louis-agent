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
[TestFixture("AUDIT_MONGO_TEST__URL")]
[TestFixture("AUDIT_DOCUMENTDB_TEST__URL")]
[Category("Integration")]
public class MongoAuditStoreContractTests(string setting) : AuditStoreContract
{
    /// <summary>How often a writer kept alive renews its lease, well inside the shortest lease a writer may hold.</summary>
    private static readonly TimeSpan Renewal = TimeSpan.FromSeconds(1);

    private AuditDatabase? _database;

    /// <summary>Stops the renewals of a writer kept alive, one for each test.</summary>
    private CancellationTokenSource _alive = new();

    /// <summary>The renewals of a writer kept alive, while the test runs.</summary>
    private Task _renewals = Task.CompletedTask;

    /// <summary>A database of the test's own, set up, and no writer kept alive yet.</summary>
    [SetUp]
    public async Task SetUpTheDatabase()
    {
        _alive = new CancellationTokenSource();
        _renewals = Task.CompletedTask;
        _database = await AuditDatabase.SetUpAsync(setting);
    }

    /// <summary>Stops any renewals, and drops the test's database.</summary>
    [TearDown]
    public async Task DropTheDatabase()
    {
        await _alive.CancelAsync();
        await _renewals;
        _alive.Dispose();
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

    /// <summary>
    /// The writer's document on the shortest lease, renewed now by the server's clock and again every second until the
    /// test ends, as a running writer renews, so an open that waits out its lease finds it renewed.
    /// </summary>
    protected override async Task KeepAliveAsync(string writer)
    {
        await RenewAsync(writer, new UpdateOptions { IsUpsert = true });
        _renewals = RenewUntilTheEndAsync(writer);
    }

    /// <summary>Renews the writer's lease a second apart until the test ends.</summary>
    private async Task RenewUntilTheEndAsync(string writer)
    {
        try
        {
            while (true)
            {
                await Task.Delay(Renewal, _alive.Token);
                await RenewAsync(writer, new UpdateOptions());
            }
        }
        catch (OperationCanceledException) when (_alive.IsCancellationRequested)
        {
            // The test ended, and its writer with it.
        }
    }

    /// <summary>Renews the writer's lease by the server's clock, on the shortest lease a writer may hold.</summary>
    private Task RenewAsync(string writer, UpdateOptions options) => _database!.Writers.UpdateOneAsync(
        Filter.Eq("_id", writer), Update.CurrentDate(RenewedAt).Set(LeaseMs, 5_000L).Set(Revoked, false), options,
        _alive.Token);

    /// <summary>The writer's document, its renewal not a date, so it can't be read as a lease.</summary>
    protected override Task MakeUntellableAsync(string writer) => _database!.Writers.InsertOneAsync(new BsonDocument
        { { "_id", writer }, { RenewedAt, "not a date" }, { LeaseMs, 5_000L }, { Revoked, false } });
}
