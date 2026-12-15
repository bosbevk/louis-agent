using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;
using LouisAgent.Core.Audit.Mongo.IntegrationTests.Writers;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Logging;
using LouisAgent.Testing.Audit;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Host;

/// <summary>
/// A host whose <c>Agent:AuditStore</c> is <c>mongo</c>, built through <c>AgentHost</c> with the part composed, on
/// MongoDB and on DocumentDB, each where its variable names a server: its engine's read and its effect leave their
/// lines in the collection, and the start log names the place and never the address's user or password.
/// </summary>
[TestFixture("AUDIT_MONGO_TEST_URL")]
[TestFixture("AUDIT_DOCUMENTDB_TEST_URL")]
[NonParallelizable]
[Category("Integration")]
public class MongoHostTests(string setting)
{
    /// <summary>The catalogue the host publishes: the tools every host proves its record on.</summary>
    private static readonly AgentCatalog Catalog = new([], [HostAuditTools.Pack]);

    private AuditDatabase? _database;

    /// <summary>A database of the test's own, set up as the person's setup makes it.</summary>
    [SetUp]
    public async Task SetUpTheDatabase() => _database = await AuditDatabase.SetUpAsync(setting);

    /// <summary>Drops the test's database, and puts the logging back, since a host configures it for the process.</summary>
    [TearDown]
    public async Task DropTheDatabase()
    {
        AgentLogging.Configure(null);
        if (_database is not null) await _database.DropAsync();
    }

    /// <summary>The engine's read leaves its end, and its quiet effect its start and its end, in the collection.</summary>
    [Test]
    public async Task AReadAndAnEffect_LeaveTheirLines_InTheCollection()
    {
        AgentEngine engine = BuildTheHost();

        await Call(engine, nameof(HostAuditTools.LookAtTheDesk));
        await Call(engine, nameof(HostAuditTools.TidyTheDesk));

        List<AuditEvent> lines = await CallRecords.EventsAsync(_database!);
        Assert.Multiple(() =>
        {
            Assert.That(StagesOf(lines, nameof(HostAuditTools.LookAtTheDesk)), Is.EqualTo(new[] { AuditStage.Ended }));
            Assert.That(StagesOf(lines, nameof(HostAuditTools.TidyTheDesk)),
                Is.EqualTo(new[] { AuditStage.Started, AuditStage.Ended }));
        });
    }

    /// <summary>The start log says where the record is kept, and holds neither the user nor the password.</summary>
    [Test]
    public void TheStartLog_NamesThePlace_ButNotTheAddressesUserOrPassword()
    {
        string log = StderrOf(() => BuildTheHost());

        // The test servers' user and password are short words, so the address's own shape is what is looked for.
        string credentials = $"{_database!.Url.Username}:{_database.Url.Password}";
        string said = string.Join('\n', log.Split('\n').Where(line => line.Contains("the database acknowledged each write")));
        Assert.Multiple(() =>
        {
            Assert.That(said, Is.Not.Empty, log);
            Assert.That(said, Does.Contain(_database.Url.DatabaseName));
            Assert.That(said, Does.Not.Contain(credentials).And.Not.Contain("@"));
        });
    }

    /// <summary>
    /// The host as a program composes it: the part on the builder, core's settings read from the configuration that
    /// names the store and its address, and the engine built through <see cref="AgentHost"/>.
    /// </summary>
    private AgentEngine BuildTheHost()
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
        [
            KeyValuePair.Create<string, string?>("Agent:AuditStore", "mongo"),
            KeyValuePair.Create<string, string?>("AuditMongo:Url", _database!.Url.ToString()),
        ]).Build();
        var agent = new LouisAgentBuilder(new ServiceCollection(), configuration).MongoAudit();
        return AgentHost.BuildToolHost(Catalog, CoreSettingsBinding.From(configuration), agent.BuildServices());
    }

    /// <summary>Calls the engine's tool of this name, as its model would.</summary>
    private static async Task Call(AgentEngine engine, string tool) =>
        await ((AIFunction)engine.Tools.Single(candidate => candidate.Name == tool)).InvokeAsync(new AIFunctionArguments());

    /// <summary>The stages of this tool's calls, in the order they were written.</summary>
    private static AuditStage[] StagesOf(List<AuditEvent> lines, string tool) =>
        [.. lines.OfType<AuditEvent.ToolCall>().Where(call => call.Tool == tool).Select(call => call.Stage)];

    /// <summary>What the host's start logs on stderr while the work runs.</summary>
    private static string StderrOf(Action work)
    {
        TextWriter original = Console.Error;
        var stderr = new StringWriter();
        Console.SetError(stderr);
        try
        {
            AgentLogging.Configure(null);
            work();
        }
        finally
        {
            Console.SetError(original);
        }

        return stderr.ToString();
    }
}
