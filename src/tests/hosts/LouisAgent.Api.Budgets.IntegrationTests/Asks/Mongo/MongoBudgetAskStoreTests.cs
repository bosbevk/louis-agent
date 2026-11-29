using LouisAgent.Api.Budgets.Asks.Mongo;
using LouisAgent.Api.Budgets.Testing.Asks;
using MongoDB.Driver;

namespace LouisAgent.Api.Budgets.IntegrationTests.Asks.Mongo;

/// <summary>
/// The MongoDB ask store keeps the contract every ask store keeps (<see cref="BudgetAskStoreContract" />), on a real
/// MongoDB (F7.3). Runs where <c>SESSIONS_MONGO_TEST_URL</c> names one, as the budget store's tests do; each test has a
/// database of its own, dropped after it.
/// </summary>
[Category("Integration")]
public class MongoBudgetAskStoreTests
{
    /// <summary>The setting that names the MongoDB the tests run against.</summary>
    private const string Setting = "SESSIONS_MONGO_TEST_URL";

    private MongoClient _client = null!;
    private string _database = null!;

    /// <summary>A client of the test's MongoDB, and a database name of this test's own.</summary>
    [SetUp]
    public void SetUp()
    {
        string? url = Environment.GetEnvironmentVariable(Setting);
        Outside.Tool(!string.IsNullOrEmpty(url), $"{Setting} isn't set: the MongoDB ask store isn't tested here");
        _client = new MongoClient(url);
        _database = $"budget_asks_test_{Guid.NewGuid():N}";
    }

    /// <summary>The test's database dropped, and the client let go.</summary>
    [TearDown]
    public async Task TearDown()
    {
        if (_client is null) return;
        await _client.DropDatabaseAsync(_database);
        _client.Dispose();
    }

    /// <summary>A store on this test's own database.</summary>
    private MongoBudgetAskStore Store() => new(_client.GetDatabase(_database));

    /// <summary>An ask is found by its chat and budget.</summary>
    [Test]
    public Task AnAsk_IsFoundByItsChatAndBudget() => BudgetAskStoreContract.AnAsk_IsFoundByItsChatAndBudget(Store());

    /// <summary>Saving the same chat and budget changes the ask.</summary>
    [Test]
    public Task SavingTheSamePair_ChangesTheAsk() => BudgetAskStoreContract.SavingTheSamePair_ChangesTheAsk(Store());

    /// <summary>Only the waiting asks are listed, the oldest first.</summary>
    [Test]
    public Task OnlyTheWaiting_AreListed_OldestFirst() =>
        BudgetAskStoreContract.OnlyTheWaiting_AreListed_OldestFirst(Store());

    /// <summary>A delete forgets the ask.</summary>
    [Test]
    public Task ADelete_ForgetsTheAsk() => BudgetAskStoreContract.ADelete_ForgetsTheAsk(Store());

    /// <summary>An ask is answered once, two answers at once, by MongoDB's conditional update.</summary>
    [Test]
    public Task AnAsk_IsAnsweredOnce() => BudgetAskStoreContract.AnAsk_IsAnsweredOnce(Store());

    /// <summary>Only a waiting ask is answered.</summary>
    [Test]
    public Task OnlyAWaitingAsk_IsAnswered() => BudgetAskStoreContract.OnlyAWaitingAsk_IsAnswered(Store());

    /// <summary>A grant is given once for the grants seen.</summary>
    [Test]
    public Task AGrant_IsGivenOnce_ForTheGrantsSeen() =>
        BudgetAskStoreContract.AGrant_IsGivenOnce_ForTheGrantsSeen(Store());

    /// <summary>A host that registered the sessions' database keeps the chats' asks in it, in MongoDB.</summary>
    [Test]
    public void WithTheSessionsDatabase_TheAsksAreKeptInMongo() =>
        Assert.That(BudgetsStartup.AskStoreFor(_client.GetDatabase(_database)), Is.TypeOf<MongoBudgetAskStore>());
}
