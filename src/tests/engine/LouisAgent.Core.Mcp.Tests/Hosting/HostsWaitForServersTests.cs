using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Mcp.Tests.Servers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Mcp.Tests.Hosting;

/// <summary>
/// No host opens a chat before its servers had their first try, whatever else its program starts, and a host that is
/// stopped meanwhile doesn't wait for them.
/// </summary>
public class HostsWaitForServersTests
{
    private MadeUpServer _gate = null!;
    private HeldRequests _held = null!;

    /// <summary>Starts a server that holds whatever it is asked.</summary>
    [SetUp]
    public async Task StartAServerThatHolds()
    {
        _gate = await MadeUpServer.StartAsync();
        _held = new HeldRequests(_ => true);
        _gate.StepsIn = _held.StepInAsync;
    }

    /// <summary>Stops it.</summary>
    [TearDown]
    public async Task StopTheServer() => await _gate.DisposeAsync();

    /// <summary>A console's chat begins once its servers were asked, so its one engine has their tools.</summary>
    [Test]
    public async Task AConsolesChat_BeginsAfterTheFirstTry()
    {
        await using ServersHost host = ServersHost.Compose(TheGate());
        bool hasBegun = false;
        string[] tools = [];

        Task running = host.Host.RunAgentAsync((AgentHostContext context, CancellationToken _) =>
        {
            hasBegun = true;
            tools = [.. context.Engine.Tools.Select(tool => tool.Name)];
            return Task.CompletedTask;
        });
        await WaitForTheHeldAskAsync(running);
        bool isEarly = hasBegun;
        _held.LetGo();
        await running.WaitAsync(HeldRequests.Patience);

        Assert.Multiple(() =>
        {
            Assert.That(isEarly, Is.False);
            Assert.That(tools, Does.Contain("gate_look"));
        });
    }

    /// <summary>
    /// A web host takes its first request once its servers were asked, also when its program has everything start at
    /// once.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AWebHost_TakesNoRequestBeforeTheFirstTry(bool startsAtOnce)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        var door = new Door();
        ServersHost.AddServers(builder, TheGate());
        builder.Services.AddSingleton<IServer>(door);
        builder.Services.Configure<HostOptions>(options => options.ServicesStartConcurrently = startsAtOnce);
        await using WebApplication app = builder.Build();

        Task starting = app.StartAsync();
        await WaitForTheHeldAskAsync(starting);
        bool isEarly = door.IsOpen;
        _held.LetGo();
        await starting.WaitAsync(HeldRequests.Patience);

        Assert.Multiple(() =>
        {
            Assert.That(isEarly, Is.False);
            Assert.That(door.IsOpen, Is.True);
        });
    }

    /// <summary>A host told to stop while it waits for its servers gives up its start, and blames nobody.</summary>
    [Test]
    public async Task AHostStoppedDuringItsStart_WaitsForNoServer()
    {
        await using ServersHost host = ServersHost.Compose(TheGate());
        Task starting = host.Host.StartAsync();
        await WaitForTheHeldAskAsync(starting);

        host.Host.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();

        Assert.That(async () => await starting.WaitAsync(HeldRequests.Patience),
            Throws.InstanceOf<OperationCanceledException>());
        Assert.That(host.Log.LinesFrom(LogLevel.Trace), Has.None.Contains("The server gate"));
    }

    /// <summary>The one server's settings.</summary>
    private Dictionary<string, McpServerOptions> TheGate() => new() { ["gate"] = _gate.Accept() };

    /// <summary>Waits until the server holds the first ask, with the start still waiting for it.</summary>
    private async Task WaitForTheHeldAskAsync(Task starting)
    {
        Task came = _held.Came;
        await Task.WhenAny(came, starting);
        Assert.That(came.IsCompletedSuccessfully && !starting.IsCompleted, Is.True, "the start waits for the server");
    }

    /// <summary>A web server that only says whether it was opened, in place of one on a port.</summary>
    private sealed class Door : IServer
    {
        /// <summary>Whether it takes requests.</summary>
        public bool IsOpen { get; private set; }

        /// <inheritdoc />
        public IFeatureCollection Features { get; } = new FeatureCollection();

        /// <summary>Opens it.</summary>
        public Task StartAsync<TContext>(IHttpApplication<TContext> application, CancellationToken cancellationToken)
            where TContext : notnull
        {
            IsOpen = true;
            return Task.CompletedTask;
        }

        /// <summary>Shuts it.</summary>
        public Task StopAsync(CancellationToken cancellationToken)
        {
            IsOpen = false;
            return Task.CompletedTask;
        }

        /// <summary>Holds nothing.</summary>
        public void Dispose()
        {
        }
    }
}
