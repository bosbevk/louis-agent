using LouisAgent.Core.Audit.Mongo.IntegrationTests.Proof;
using LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Logging;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Host;

/// <summary>
/// The store's start log of the rights its address's user holds, on MongoDB only, where its variable names a server
/// and a privilege scoped to a collection is stored: the user the setup makes draws no warning, and the admin the
/// tests sign in as is named with the actions it may take beyond the store's.
/// </summary>
[NonParallelizable]
[Category("Integration")]
public class MongoStartRightsUserTests
{
    /// <summary>The setting that names the MongoDB the tests run against.</summary>
    private const string Setting = "AUDIT_MONGO_TEST__URL";

    private AuditDatabase? _database;
    private StoreUser? _user;

    /// <summary>A database of the test's own, set up as the person's setup makes it.</summary>
    [SetUp]
    public async Task SetUpTheDatabase() => _database = await AuditDatabase.SetUpAsync(Setting);

    /// <summary>Puts the logging back, and drops the test's user, its role and its database.</summary>
    [TearDown]
    public async Task DropTheUserAndTheDatabase()
    {
        AgentLogging.Configure(null);
        if (_user is not null) await _user.DropAsync();
        if (_database is not null) await _database.DropAsync();
    }

    /// <summary>The store's start, signed in as the user the setup makes, names no right beyond the store's.</summary>
    [Test]
    public async Task AsTheSetupsUser_TheStartNamesNoRightBeyondTheStores()
    {
        string? server = Environment.GetEnvironmentVariable(Setting);
        _user = await StoreUser.MakeAsync(_database!.Client, MongoUrl.Create(server), _database.Url.DatabaseName,
            StoreUser.TheStoresPrivileges(_database.Url.DatabaseName));
        var options = new MongoAuditOptions { Url = _user.Url.ToString() };

        string stderr = MongoHostTests.StderrOf(() =>
            MongoAuditStore.Create(options, TimeProvider.System, new HostLimits()));

        Assert.That(stderr, Does.Not.Contain("the address's user"));
    }

    /// <summary>The store's start, signed in as the admin the tests use, names the actions beyond the store's.</summary>
    [Test]
    public void AsTheAdmin_TheStartNamesTheActionsBeyondTheStores()
    {
        string stderr = MongoHostTests.StderrOf(() =>
            MongoAuditStore.Create(_database!.Options, TimeProvider.System, new HostLimits()));

        Assert.That(stderr, Does.Contain("the address's user may also").And.Contain("remove"));
    }
}
