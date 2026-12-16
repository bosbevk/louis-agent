using LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof;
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
/// The store signed in as a user of its own: one that may only find and insert lines appends, one that may not find
/// them is refused by the server itself, never taken for a missing setup, and no refusal shows who signed in. On
/// MongoDB only, where its variable names a server: DocumentDB Local stores no collection-scoped privilege.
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
    /// A server out of reach for as long as the address says the driver waits refuses the line with the driver's own
    /// timeout, never the host's longer limit, and the refusal is one line that names neither the store's user nor its
    /// password.
    /// </summary>
    [Test]
    public async Task AServerOutOfReach_RefusesTheLineWithTheDriversTimeout_NamingNoUserOrPassword()
    {
        await MakeTheUserAsync(StoreUser.TheStoresPrivileges(_database!.Url.DatabaseName));
        await using FaultyNetwork network = FaultyNetwork.To(_database.Url);
        var impatient = new MongoUrlBuilder($"{_user!.Url}") { ServerSelectionTimeout = TimeSpan.FromSeconds(2) };
        // On a clock that never moves, only the driver can end a wait.
        var sink = new ChainedAuditSink(MongoAuditStore.Create(network.Through(impatient.ToMongoUrl()),
            new FakeTimeProvider(DateTimeOffset.UtcNow), new HostLimits()));
        network.GoAwayNow();

        // The first line only finds the connection cut; the second waits for a server.
        Assert.CatchAsync<AuditUnavailableException>(() => WriteWithinReasonAsync(sink, "op-1"));
        var refused = Assert.CatchAsync<AuditUnavailableException>(() => WriteWithinReasonAsync(sink, "op-2"));

        Assert.Multiple(() =>
        {
            Assert.That(refused?.Message, Does.Contain("wasn't written: the line at its end couldn't be read")
                .And.Contain("(TimeoutException: A timeout occurred after "));
            Assert.That(refused?.Message.Split('\n'), Has.Length.EqualTo(1), "the driver's stack trace came along");
            Assert.That(refused?.Message, Does.Not.Contain("00:00:30").And.Not.Contain("AuditLockTimeout"));
            Assert.That(refused?.Message, Does.Not.Contain(_user.Url.Username).And.Not.Contain(_user.Url.Password));
            Assert.That(refused?.InnerException, Is.InstanceOf<TimeoutException>());
            Assert.That(sink.EnsureReady, Throws.Nothing);
        });
    }

    /// <summary>
    /// Writes an operation's record, failing the test rather than hanging it if nothing ends the wait.
    /// </summary>
    private static Task WriteWithinReasonAsync(ChainedAuditSink sink, string operation) =>
        sink.WriteAsync(Record(operation), CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(20));

    /// <summary>
    /// The store on the test's database, signed in as a user of its own holding these privileges alone.
    /// </summary>
    private async Task<MongoAuditStore> AsUserAsync(BsonArray privileges)
    {
        await MakeTheUserAsync(privileges);
        var options = new MongoAuditOptions { Url = _user!.Url.ToString() };
        return MongoAuditStore.Create(options, TimeProvider.System, new HostLimits());
    }

    /// <summary>Makes the test's user, holding these privileges alone.</summary>
    private async Task MakeTheUserAsync(BsonArray privileges)
    {
        string? server = Environment.GetEnvironmentVariable(Setting);
        _user = await StoreUser.MakeAsync(_database!.Client, MongoUrl.Create(server), _database.Url.DatabaseName,
            privileges);
    }

    /// <summary>A call's end, the same for every operation but its id.</summary>
    private static AuditEvent.ToolCall Record(string operation) => new(operation, "call-1", "WriteFile",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: false,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Ended,
        AuditOutcome.Ran, "s-1", 1, "cli", AuditAttribution.Ungated, DateTimeOffset.UtcNow);
}
