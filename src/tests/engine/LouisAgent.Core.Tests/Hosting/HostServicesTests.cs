using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Audit;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Audit;
using LouisAgent.Core.Hosting.Discovery;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Web;
using LouisAgent.Core.Web.Abstractions.Search;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Hosting;

/// <summary>
/// What a host's program composes reaches the engine: the web access it hands <see cref="AgentHost"/> is the one
/// every toolset context answers from, and none means the Null Object. The bug this pins: the bootstrap started the
/// telemetry but built its engine factory without the services, so every host read the web through
/// <see cref="NoWebAccess"/>.
/// </summary>
[NonParallelizable]
public class HostServicesTests
{
    /// <summary>Core's settings for these hosts: the test's agent, and the model's defaults.</summary>
    private static readonly CoreSettings Settings = new(TestPaths.Agent(), new LlmSettings(), new EngineLimits());

    /// <summary>Puts the logging back after each test, since a host configures it for the whole process.</summary>
    [TearDown]
    public void TearDown() => AgentLogging.Configure(null);

    /// <summary>The web access the program gave is the one the engine's toolsets read through.</summary>
    [Test]
    public void TheWebAccessTheProgramGave_IsTheEngines()
    {
        var web = new WebParts(new UnavailableSearchProvider("test", "a test's search"), new WebLimits());

        AgentHostContext host = AgentHost.Build(Settings, new NoModelFactory(),
            services: new HostServices(Web: (_, _, _) => web, Audit: InMemoryAuditSink.Shared));

        Assert.That(host.Engines.Context.Web, Is.SameAs(web));
    }

    /// <summary>A host given no web reads no web at all.</summary>
    [Test]
    public void NoWebGiven_MeansTheEngineHasNoWebAccess()
    {
        AgentHostContext host = AgentHost.Build(Settings, new NoModelFactory(), services: InMemoryAuditSink.Services);

        Assert.That(host.Engines.Context.Web, Is.TypeOf<NoWebAccess>());
    }

    /// <summary>The discovery the program gave is started with the host's engine, once it's built.</summary>
    [Test]
    public void TheDiscoveryTheProgramGave_IsStartedWithTheEngine()
    {
        var discovery = new RecordingDiscovery();

        AgentHostContext host = AgentHost.Build(Settings, new NoModelFactory(),
            services: new HostServices(Discovery: discovery, Audit: InMemoryAuditSink.Shared));

        Assert.That(discovery.StartedWith, Is.SameAs(host.Engine));
    }

    /// <summary>
    /// The audit sink the program gave is the one every tool of the host's engine is audited through.
    /// </summary>
    [Test]
    public async Task TheAuditSinkTheProgramGave_RecordsEveryCall()
    {
        var sink = new InMemoryAuditSink();

        AgentHostContext host = AgentHost.Build(Settings, new NoModelFactory(),
            services: new HostServices(Audit: sink));
        AIFunction clock = host.Engine.Tools.OfType<AIFunction>().First(tool => tool.Name == "GetToday");
        await clock.InvokeAsync(new AIFunctionArguments());

        Assert.Multiple(() =>
        {
            Assert.That(host.Engine.Tools, Has.All.InstanceOf<AuditedTool>());
            Assert.That(sink.Records.Select(record => record.Tool), Has.Member("GetToday"));
        });
    }

    /// <summary>
    /// A host with a log folder and no sink of the program's own records every call in the file under that folder.
    /// </summary>
    [Test]
    public async Task ALogFolder_IsWhereTheHostsCallsAreRecorded()
    {
        string logs = Directory.CreateTempSubdirectory("host-audit-").FullName;
        try
        {
            var agent = TestPaths.Agent();
            agent.LogDirectory = logs;
            var settings = new CoreSettings(agent, new LlmSettings(), new EngineLimits());

            AgentHostContext host = AgentHost.Build(settings, new NoModelFactory());
            AIFunction clock = host.Engine.Tools.OfType<AIFunction>().First(tool => tool.Name == "GetToday");
            await clock.InvokeAsync(new AIFunctionArguments());

            // No folder reads as no record at all.
            string folder = AuditFormat.FolderIn(Path.Combine(logs, AuditRecord.Folder));
            string[] months = Directory.Exists(folder) ? Directory.GetFiles(folder, "audit-*") : [];
            Assert.That(months.Select(File.ReadAllText), Has.Some.Contain("\"GetToday\""));
        }
        finally
        {
            AgentLogging.Configure(null);
            Directory.Delete(logs, recursive: true);
        }
    }

    /// <summary>A host given no services finds tools nowhere.</summary>
    [Test]
    public void NoServices_MeansNoDiscovery() =>
        Assert.That(HostServices.None.DiscoveryOrNone, Is.SameAs(NoToolDiscovery.Instance));

    /// <summary>A discovery that remembers the engine it was started with.</summary>
    private sealed class RecordingDiscovery : IToolDiscovery
    {
        /// <summary>The engine it was started with; none before it is.</summary>
        public AgentEngine? StartedWith { get; private set; }

        /// <summary>Remembers the engine.</summary>
        public void Start(AgentEngine engine) => StartedWith = engine;
    }

    /// <summary>A client factory that hands back a fake model, so no host here calls one.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        /// <summary>The fake model, whatever is asked for.</summary>
        public IChatClient Create(LlmOptions options) => new FakeChatClient();

        /// <summary>The standard mapper, since nothing is recorded.</summary>
        public IUsageMapper CreateUsageMapper(LlmOptions options) => new StandardUsageMapper();
    }
}
