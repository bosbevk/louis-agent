using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Audit;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Tests.Audit.Sinks;

namespace LouisAgent.Core.Tests.Hosting.Audit;

/// <summary>
/// <c>Agent:AuditStore</c> picks where a host's record is kept: <c>file</c> opens the folder as it always did, and
/// <c>mongo</c> opens the store a library composed, recovered before any engine runs a tool and said in the start log
/// in the database's own words. <c>mongo</c> with nothing composed, or beside a program's own sink, stops the host,
/// naming its settings.
/// </summary>
[NonParallelizable]
public class AuditRecordStoreTests
{
    private string _logs = null!;
    private string _workspace = null!;

    /// <summary>A logs folder of the test's own, and an agent's workspace apart from it.</summary>
    [SetUp]
    public void MakeTheFolders()
    {
        _logs = Directory.CreateTempSubdirectory("audit-store-").FullName;
        _workspace = Directory.CreateTempSubdirectory("audit-store-workspace-").FullName;
    }

    /// <summary>Takes the folders away, and puts the logging back.</summary>
    [TearDown]
    public void TearDown()
    {
        AgentLogging.Configure(null);
        Directory.Delete(_logs, recursive: true);
        Directory.Delete(_workspace, recursive: true);
    }

    /// <summary>
    /// The composed store is opened from the host's settings and limits, wrapped in the chain, and recovered before
    /// the host goes on; the start log says where the record is and that the database acknowledged each write, with
    /// no folder and no file-system fact.
    /// </summary>
    [Test]
    public void Mongo_OpensTheComposedStore_RecoversItFirst_AndSaysTheDatabasesSentence()
    {
        var store = new FakeAuditStore();
        store.GoneStarts.Add(OpenStart());
        var limits = new HostLimits();
        var agent = new AgentOptions { AuditStore = AuditStoreKind.Mongo };
        (AgentOptions, HostLimits)? given = null;
        var opener = new AuditStoreOpener(AuditStoreKind.Mongo, (options, hostLimits) =>
        {
            given = (options, hostLimits);
            return store;
        });
        IAuditSink? record = null;

        string log = StderrOf(() => record = AuditRecord.Open(agent, limits, new HostServices(AuditStores: [opener])));

        Assert.Multiple(() =>
        {
            Assert.That(record, Is.TypeOf<ChainedAuditSink>());
            Assert.That(given, Is.EqualTo((agent, limits)));
            Assert.That(store.Claimed, Is.True);
            Assert.That(store.Lines, Has.Count.EqualTo(2), "the claim and the gone start's unknown end");
            Assert.That(log, Does.Contain("Audit record: memory; the database acknowledged each write"));
            Assert.That(log, Does.Contain("now read as unknown: 1"));
            Assert.That(log, Does.Not.Contain("synced").And.Not.Contain("folder").And.Not.Contain("power cut"));
        });
    }

    /// <summary>
    /// <c>mongo</c> with no opener composed stops the host naming the setting and the part that composes it, and
    /// opens nothing.
    /// </summary>
    [Test]
    public void Mongo_WithNothingComposed_StopsTheHost_NamingTheSettingAndThePart()
    {
        var agent = new AgentOptions
        {
            AuditStore = AuditStoreKind.Mongo,
            LogDirectory = _logs,
            WorkspaceRoot = _workspace
        };

        Assert.Multiple(() =>
        {
            Assert.That(() => AuditRecord.Open(agent, new HostLimits(), HostServices.None),
                Throws.InvalidOperationException.With.Message.Contains("Agent:AuditStore is mongo")
                    .And.Message.Contains("MongoAudit()"));
            Assert.That(Directory.Exists(Path.Combine(_logs, AuditRecord.Folder)), Is.False);
        });
    }

    /// <summary>
    /// A program's own sink beside <c>mongo</c> stops the host, naming the setting and the sink, and the composed
    /// store is never opened.
    /// </summary>
    [Test]
    public void Mongo_BesideAnOwnSink_StopsTheHost_NamingBoth()
    {
        bool opened = false;
        var opener = new AuditStoreOpener(AuditStoreKind.Mongo, (_, _) =>
        {
            opened = true;
            return new FakeAuditStore();
        });
        var services = new HostServices(Audit: new ChainedAuditSink(new FakeAuditStore()), AuditStores: [opener]);

        Assert.Multiple(() =>
        {
            Assert.That(() => AuditRecord.Open(new AgentOptions { AuditStore = AuditStoreKind.Mongo },
                    new HostLimits(), services),
                Throws.InvalidOperationException.With.Message.Contains("Agent:AuditStore is mongo")
                    .And.Message.Contains("ChainedAuditSink"));
            Assert.That(opened, Is.False);
        });
    }

    /// <summary>
    /// <c>file</c> opens the folder as it always did, the composed store left alone, and the workspace check still
    /// stops a folder the agent's tools could reach.
    /// </summary>
    [Test]
    public void File_OpensTheFolder_WithTheWorkspaceCheck_AndLeavesTheComposedStoreAlone()
    {
        bool opened = false;
        var opener = new AuditStoreOpener(AuditStoreKind.Mongo, (_, _) =>
        {
            opened = true;
            return new FakeAuditStore();
        });
        var services = new HostServices(AuditStores: [opener]);
        var outside = new AgentOptions
        {
            AuditStore = AuditStoreKind.File,
            LogDirectory = _logs,
            WorkspaceRoot = _workspace
        };
        var inside = new AgentOptions
        {
            AuditStore = AuditStoreKind.File,
            LogDirectory = _workspace,
            WorkspaceRoot = _workspace
        };

        Assert.Multiple(() =>
        {
            Assert.That(() => StderrOf(() => AuditRecord.Open(outside, new HostLimits(), services)), Throws.Nothing);
            Assert.That(Directory.Exists(Path.Combine(_logs, AuditRecord.Folder)), Is.True);
            Assert.That(() => AuditRecord.Open(inside, new HostLimits(), services),
                Throws.InvalidOperationException.With.Message.Contains("lies inside Agent:WorkspaceRoot"));
            Assert.That(opened, Is.False);
        });
    }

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

    /// <summary>An effect's start that a writer, now gone, never ended.</summary>
    private static AuditEvent.ToolCall OpenStart() => new("op-1", "call-1", "GitPush",
        new AuditEffect(ReadOnly: false, Destructive: true, Idempotent: false, OpenWorld: true,
            Source: EffectSource.Declared), [], "5f1a0c3b9d2e4a68", AuditStage.Started,
        Outcome: null, "s-1", 1, "cli", AuditAttribution.Ungated,
        new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
}
