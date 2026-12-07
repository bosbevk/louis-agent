using LouisAgent.Acp.Config;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Llm.UsageMapping;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Acp.Tests.Hosting;

/// <summary>
/// The ACP server runs the host the builder made. Started from a built host, it answers on stdout
/// exactly as the server answers when it is handed the same engine directly.
/// </summary>
[NonParallelizable]
public class AcpOnTheBuilderTests
{
    /// <summary>The one line Rider sends first.</summary>
    private const string Initialize =
        """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":1}}""";

    private string _program = null!;

    /// <summary>A program's folder of the test's own, holding its appsettings.json, as a real program's does.</summary>
    [SetUp]
    public void SetUp()
    {
        _program = Directory.CreateTempSubdirectory("acp-program-").FullName;
        File.WriteAllText(Path.Combine(_program, "appsettings.json"), "{}");
    }

    /// <summary>The test's folder gone.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_program, recursive: true);

    /// <summary>.NET's console host builder, started in the program's folder.</summary>
    private HostApplicationBuilder Builder() =>
        Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { ContentRootPath = _program });

    /// <summary><c>RunAcpAsync</c> on a built host answers <c>initialize</c> as the server does.</summary>
    [Test]
    public async Task TheServerFromABuiltHost_AnswersInitialize_AsTheServerDoes()
    {
        var context = AgentHost.Build(new CoreSettings(TestPaths.Agent(), new LlmSettings(), new EngineLimits()),
            new NoModelFactory(), services: InMemoryAuditSink.Services);
        var builder = Builder();
        builder.AddLouisAgent(agent => agent.Acp());
        // The context the test can build without this PC's settings, in place of the one built from the environment.
        builder.Services.AddSingleton(context);
        using var host = builder.Build();

        string fromTheHost = await StdoutOfAsync(() => host.RunAcpAsync());
        string direct = await StdoutOfAsync(() =>
            new AcpServer(context.Engine, new AcpLimits(), usageInChat: context.Agent.UsageInChat).RunAsync());

        Assert.Multiple(() =>
        {
            Assert.That(fromTheHost, Does.Contain("\"id\":1"));
            Assert.That(fromTheHost, Is.EqualTo(direct));
        });
    }

    /// <summary>
    /// The server owns the host it runs on: a hosted service registered on the builder is started before the server
    /// answers and stopped once Rider closes the pipe.
    /// </summary>
    [Test]
    public async Task TheServer_StartsAndStopsTheHostsServices()
    {
        var steps = new List<string>();
        var builder = Builder();
        builder.AddLouisAgent(agent => agent.Acp());
        var settings = new CoreSettings(TestPaths.Agent(), new LlmSettings(), new EngineLimits());
        builder.Services.AddSingleton(AgentHost.Build(settings, new NoModelFactory(),
            services: InMemoryAuditSink.Services));
        builder.Services.AddHostedService(_ => new RecordingService(steps));
        var host = builder.Build();

        await StdoutOfAsync(() => host.RunAcpAsync());

        Assert.That(steps, Is.EqualTo(new[] { "start", "stop" }));
    }

    /// <summary>A hosted service that writes down its start and its stop.</summary>
    private sealed class RecordingService(List<string> steps) : IHostedService
    {
        /// <summary>Writes down its start.</summary>
        public Task StartAsync(CancellationToken cancellationToken)
        {
            steps.Add("start");
            return Task.CompletedTask;
        }

        /// <summary>Writes down its stop.</summary>
        public Task StopAsync(CancellationToken cancellationToken)
        {
            steps.Add("stop");
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// What a server writes to stdout when Rider sends it the one initialize line and closes the pipe.
    /// </summary>
    private static async Task<string> StdoutOfAsync(Func<Task> run)
    {
        var (originalIn, originalOut) = (Console.In, Console.Out);
        var stdout = new StringWriter();
        Console.SetIn(new StringReader(Initialize + Environment.NewLine));
        Console.SetOut(stdout);
        try
        {
            await run();
        }
        finally
        {
            Console.SetIn(originalIn);
            Console.SetOut(originalOut);
        }

        return stdout.ToString();
    }

    /// <summary>A model that is never asked: <c>initialize</c> needs none.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        /// <summary>The fake model.</summary>
        public IChatClient Create(LlmOptions options) => new FakeChatClient();

        /// <summary>The standard usage mapping.</summary>
        public IUsageMapper CreateUsageMapper(LlmOptions options) => new StandardUsageMapper();
    }
}
