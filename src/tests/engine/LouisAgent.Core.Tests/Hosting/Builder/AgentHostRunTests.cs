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
/// the context, runs its chat or its protocol, then stops the host and disposes it, even when the run fails. When the
/// host is asked to stop, the run is cancelled and joined first, with a grace period as the last resort (FX278, Louis's
/// pick: "graceful shutdown gets an opportunity to finish; it does not get unlimited time").
/// </summary>
public class AgentHostRunTests
{
    /// <summary>A short grace for the tests, so a run past it is found quickly.</summary>
    private static readonly TimeSpan Grace = TimeSpan.FromMilliseconds(500);

    /// <summary>The host starts, the run runs, the host stops and is disposed, in that order.</summary>
    [Test]
    public async Task TheHost_StartsRunsStopsAndIsDisposed_InOrder()
    {
        var steps = new Steps();
        using var host = HostWith(steps);

        await host.RunAgentAsync((_, _) =>
        {
            steps.Add("run");
            return Task.CompletedTask;
        });

        Assert.That(steps.All, Is.EqualTo(new[] { "start", "run", "stop", "dispose" }));
    }

    /// <summary>A run that fails still stops and disposes the host, and its failure reaches the caller.</summary>
    [Test]
    public void ARunThatFails_StillStopsAndDisposesTheHost()
    {
        var steps = new Steps();
        using var host = HostWith(steps);

        Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.RunAgentAsync((_, _) => throw new InvalidOperationException("the chat broke")));

        Assert.That(steps.All, Is.EqualTo(new[] { "start", "stop", "dispose" }));
    }

    /// <summary>
    /// A run that honours its token is cancelled when the host is asked to stop, and has ended before the host's
    /// services stop and the host is disposed.
    /// </summary>
    [Test]
    public async Task ARunThatHonoursItsToken_EndsBeforeTheHostStops()
    {
        var steps = new Steps();
        using var host = HostWith(steps);

        var running = RunInBackground(host, async (_, stopping) =>
        {
            await Task.Delay(Timeout.Infinite, stopping).ContinueWith(_ => { });
            steps.Add("run ended");
        });
        await AskToStopAsync(host, steps);

        Assert.Multiple(() =>
        {
            Assert.That(Finished(running), Is.True, "the run ended when it was cancelled");
            Assert.That(steps.All, Is.EqualTo(new[] { "start", "run ended", "stop", "dispose" }));
        });
    }

    /// <summary>
    /// A run that finishes inside the grace period, though it ignores its token, is waited for: the host stops only
    /// after it.
    /// </summary>
    [Test]
    public async Task ARunThatFinishesInsideTheGrace_IsWaitedFor()
    {
        var steps = new Steps();
        using var host = HostWith(steps);

        var running = RunInBackground(host, async (_, stopping) =>
        {
            await Task.Delay(Timeout.Infinite, stopping).ContinueWith(_ => { });
            Thread.Sleep(Grace / 5);
            steps.Add("run ended");
        });
        await AskToStopAsync(host, steps);

        Assert.Multiple(() =>
        {
            Assert.That(Finished(running), Is.True);
            Assert.That(steps.All, Is.EqualTo(new[] { "start", "run ended", "stop", "dispose" }));
        });
    }

    /// <summary>
    /// A run blocked on a read, which no token can interrupt, is abandoned once the grace period is up: the host
    /// stops and is disposed without it, and the run is still blocked.
    /// </summary>
    [Test]
    public async Task ARunBlockedOnARead_IsAbandonedAfterTheGrace()
    {
        var steps = new Steps();
        using var host = HostWith(steps);
        using var read = new ManualResetEventSlim();
        try
        {
            var running = RunInBackground(host, (_, _) =>
            {
                read.Wait();
                steps.Add("read returned");
                return Task.CompletedTask;
            });
            await AskToStopAsync(host, steps);

            Assert.Multiple(() =>
            {
                Assert.That(Finished(running), Is.True, "the host's run returned after the grace");
                Assert.That(steps.All, Is.EqualTo(new[] { "start", "stop", "dispose" }), "the read never returned");
            });
        }
        finally
        {
            read.Set();
        }
    }

    /// <summary>
    /// A run that would finish only after the grace period is left behind: the host doesn't wait past the grace.
    /// </summary>
    [Test]
    public async Task ARunPastTheGrace_IsLeftBehind()
    {
        var steps = new Steps();
        using var host = HostWith(steps);
        using var release = new ManualResetEventSlim();

        var running = RunInBackground(host, async (_, stopping) =>
        {
            await Task.Delay(Timeout.Infinite, stopping).ContinueWith(_ => { });
            release.Wait(Grace * 4);
            steps.Add("run ended");
        });
        await AskToStopAsync(host, steps);
        bool finishedBeforeTheRun = Finished(running) && !steps.All.Contains("run ended");
        release.Set();

        Assert.That(finishedBeforeTheRun, Is.True, "the host stopped without waiting for the late run");
    }

    /// <summary>Runs the host in the background, with the tests' short grace.</summary>
    private static Task RunInBackground(IHost host, Func<AgentHostContext, CancellationToken, Task> run) =>
        Task.Run(() => host.RunAgentAsync(run, Grace));

    /// <summary>Waits for the host to start, then asks it to stop, as a SIGTERM does.</summary>
    private static async Task AskToStopAsync(IHost host, Steps steps)
    {
        await WaitUntilAsync(() => steps.All.Contains("start"));
        host.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
        await WaitUntilAsync(() => steps.All.Contains("dispose"));
    }

    /// <summary>Whether the host's run has returned.</summary>
    private static bool Finished(Task running) => running.Wait(TimeSpan.FromSeconds(10));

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
    private static IHost HostWith(Steps steps)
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

    /// <summary>What happened, in order, from any thread.</summary>
    private sealed class Steps
    {
        private readonly List<string> _steps = [];
        private readonly Lock _gate = new();

        public string[] All
        {
            get
            {
                lock (_gate) return [.. _steps];
            }
        }

        public void Add(string step)
        {
            lock (_gate) _steps.Add(step);
        }
    }

    /// <summary>A hosted service that writes down its start and its stop.</summary>
    private sealed class RecordingService(Steps steps) : IHostedService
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
    private sealed class RecordingResource(Steps steps) : IDisposable
    {
        public void Dispose() => steps.Add("dispose");
    }

    /// <summary>A model that is never asked.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        public IChatClient Create(LlmOptions options) => new FakeChatClient();
    }
}
