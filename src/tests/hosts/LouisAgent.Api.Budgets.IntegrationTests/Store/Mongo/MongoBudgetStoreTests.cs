using LouisAgent.Api.Budgets.Store.Mongo;
using LouisAgent.Api.Budgets.Testing.Store;
using MongoDB.Driver;

namespace LouisAgent.Api.Budgets.IntegrationTests.Store.Mongo;

/// <summary>
/// The MongoDB budget store keeps the contract every budget store keeps (<see cref="BudgetStoreContract" />), on a
/// real MongoDB. Runs where <c>SESSIONS_MONGO_TEST_URL</c> names one, the setting the session store's tests read,
/// since the budgets live in the chats' database; each test has a database of its own, dropped after it.
/// </summary>
[Category("Integration")]
public class MongoBudgetStoreTests
{
    /// <summary>The setting that names the MongoDB the tests run against.</summary>
    private const string Setting = "SESSIONS_MONGO_TEST_URL";

    private MongoClient _client = null!;
    private string _database = null!;

    [SetUp]
    public void SetUp()
    {
        string? url = Environment.GetEnvironmentVariable(Setting);
        Outside.Tool(!string.IsNullOrEmpty(url), $"{Setting} isn't set: the MongoDB budget store isn't tested here");
        _client = new MongoClient(url);
        _database = $"budgets_test_{Guid.NewGuid():N}";
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_client is null) return;
        await _client.DropDatabaseAsync(_database);
        _client.Dispose();
    }

    /// <summary>A store on this test's own database.</summary>
    private MongoBudgetStore Store() => new(_client.GetDatabase(_database));

    /// <summary>A saved budget is listed as it was saved, its limit and warnings as decimals.</summary>
    [Test]
    public Task ASavedBudget_IsListedAsItWasSaved() => BudgetStoreContract.ASavedBudget_IsListedAsItWasSaved(Store());

    /// <summary>Saving under a kept id changes that budget.</summary>
    [Test]
    public Task SavingUnderAKeptId_ChangesIt() => BudgetStoreContract.SavingUnderAKeptId_ChangesIt(Store());

    /// <summary>The budgets come by id.</summary>
    [Test]
    public Task TheBudgets_AreListedById() => BudgetStoreContract.TheBudgets_AreListedById(Store());

    /// <summary>A delete forgets the budget.</summary>
    [Test]
    public Task ADelete_ForgetsTheBudget() => BudgetStoreContract.ADelete_ForgetsTheBudget(Store());

    /// <summary>A host that registered the sessions' database keeps its budgets in it, in MongoDB.</summary>
    [Test]
    public void WithTheSessionsDatabase_TheBudgetsAreKeptInMongo() =>
        Assert.That(BudgetsStartup.StoreFor(_client.GetDatabase(_database)), Is.TypeOf<MongoBudgetStore>());
}
