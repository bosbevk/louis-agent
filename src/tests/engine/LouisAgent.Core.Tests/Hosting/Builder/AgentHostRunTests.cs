using LouisAgent.Core.Config;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Core.Tests.Hosting.Builder;

/// <summary>
/// A console host owns the host it was given (Louis's pick C2 of #604's review): it starts the host before it takes
/// the context, runs its chat or its protocol, then stops the host and disposes it, even when the run fails, so a
/// hosted service a part registers gets its start and its stop, and nothing the host holds leaks.
/// </summary>
public class AgentHostRunTests
{
    /// <summary>The host starts, the run runs, the host stops and is disposed, in that order.</summary>
    [Test]
    public async Task TheHost_StartsRunsStopsAndIsDisposed_InOrder()
    {
        var steps = new List<string>();
        using var host = HostWith(steps);

        await host.RunAgentAsync(_ =>
        {
            steps.Add("run");
            return Task.CompletedTask;
        });

        Assert.That(steps, Is.EqualTo(new[] { "start", "run", "stop", "dispose" }));
    }

    /// <summary>A run that fails still stops and disposes the host, and its failure reaches the caller.</summary>
    [Test]
    public void ARunThatFails_StillStopsAndDisposesTheHost()
    {
        var steps = new List<string>();
        using var host = HostWith(steps);

        Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.RunAgentAsync(_ => throw new InvalidOperationException("the chat broke")));

        Assert.That(steps, Is.EqualTo(new[] { "start", "stop", "dispose" }));
    }

    /// <summary>
    /// A host asked to stop, as a SIGTERM asks it, ends a run that is still going, and is stopped and disposed: the
    /// chat doesn't watch the host, so the host's stop is what ends it.
    /// </summary>
    [Test]
    public async Task AHostAskedToStop_EndsTheRun_AndStopsTheHost()
    {
        var steps = new List<string>();
        using var host = HostWith(steps);
        var never = new TaskCompletionSource();

        var running = host.RunAgentAsync(_ => never.Task);
        host.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
        var finished = await Task.WhenAny(running, Task.Delay(TimeSpan.FromSeconds(10)));

        Assert.Multiple(() =>
        {
            Assert.That(finished, Is.SameAs(running), "the run ended when the host was asked to stop");
            Assert.That(steps, Is.EqualTo(new[] { "start", "stop", "dispose" }));
        });
    }

    /// <summary>
    /// A run that blocks before it hands back a task, as a console read does, still ends when the host is asked to
    /// stop: the run is started off the caller's thread, so the stop can be watched.
    /// </summary>
    [Test]
    public async Task ARunThatBlocks_StillEnds_WhenTheHostIsAskedToStop()
    {
        var steps = new List<string>();
        using var host = HostWith(steps);
        using var gate = new ManualResetEventSlim();
        try
        {
            var running = Task.Run(() => host.RunAgentAsync(_ =>
            {
                gate.Wait();
                return Task.CompletedTask;
            }));
            await WaitUntilAsync(() => steps.Contains("start"));
            host.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
            var finished = await Task.WhenAny(running, Task.Delay(TimeSpan.FromSeconds(10)));

            Assert.That(finished, Is.SameAs(running), "the run ended when the host was asked to stop");
        }
        finally
        {
            gate.Set();
        }
    }

    /// <summary>Waits, at most ten seconds, until a condition holds.</summary>
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition() && DateTime.UtcNow < deadline)
            await Task.Delay(10);
    }

    /// <summary>
    /// A host on the builder, its context built offline, with a hosted service and a disposable singleton that
    /// write down what happens to them.
    /// </summary>
    private static IHost HostWith(List<string> steps)
    {
        var builder = Host.CreateApplicationBuilder([]);
        builder.AddLouisAgent(_ => { },
            (catalog, services) => AgentHost.Build(new LlmOptions(), TestPaths.Agent(), new NoModelFactory(), catalog,
                services));
        builder.Services.AddHostedService(_ => new RecordingService(steps));
        builder.Services.AddSingleton(_ => new RecordingResource(steps));
        var host = builder.Build();
        // Made now, so the host has it to dispose.
        host.Services.GetRequiredService<RecordingResource>();
        return host;
    }

    /// <summary>A hosted service that writes down its start and its stop.</summary>
    private sealed class RecordingService(List<string> steps) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            steps.Add("start");
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            steps.Add("stop");
            return Task.CompletedTask;
        }
    }

    /// <summary>Something the host holds, which writes down when it is disposed.</summary>
    private sealed class RecordingResource(List<string> steps) : IDisposable
    {
        public void Dispose() => steps.Add("dispose");
    }

    /// <summary>A model that is never asked.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        public IChatClient Create(LlmOptions options) => new FakeChatClient();
    }
}
