using LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Logging;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Host;

/// <summary>
/// The store's start, signed in as the admin the tests use, on MongoDB and on DocumentDB, each where its variable names
/// a server: its log names the actions the address's user may take beyond finding and inserting lines, or says the
/// rights couldn't be read where the engine doesn't tell them, and the store opens either way.
/// </summary>
[TestFixture("AUDIT_MONGO_TEST__URL")]
[TestFixture("AUDIT_DOCUMENTDB_TEST__URL")]
[NonParallelizable]
[Category("Integration")]
public class MongoStartRightsTests(string setting)
{
    private AuditDatabase? _database;

    /// <summary>A database of the test's own, set up as the person's setup makes it.</summary>
    [SetUp]
    public async Task SetUpTheDatabase() => _database = await AuditDatabase.SetUpAsync(setting);

    /// <summary>Drops the test's database, and puts the logging back.</summary>
    [TearDown]
    public async Task DropTheDatabase()
    {
        AgentLogging.Configure(null);
        if (_database is not null) await _database.DropAsync();
    }

    /// <summary>
    /// As the admin, the start names the actions beyond the store's, or that the rights couldn't be read, and opens.
    /// </summary>
    [Test]
    public void AsTheAdmin_TheStartNamesTheRightsBeyondTheStores_OrThatTheyCouldntBeRead()
    {
        MongoAuditStore? store = null;

        string stderr = MongoHostTests.StderrOf(() =>
            store = MongoAuditStore.Create(_database!.Options, TimeProvider.System, new HostLimits()));

        Assert.Multiple(() =>
        {
            Assert.That(stderr, Does.Contain("the address's user may also").Or.Contain("rights couldn't be read"));
            Assert.That(store, Is.Not.Null);
        });
    }
}
