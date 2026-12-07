using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Core.Tests.Hosting.Builder;

/// <summary>
/// A console host owns the host it was given: it starts the host before it takes the context, runs its chat or its
/// protocol, then stops the host and disposes it, even when the run fails. When the host is asked to stop, the run is
/// cancelled and joined first, with a grace period as the last resort: a graceful shutdown gets an opportunity to
/// finish, not unlimited time.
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
    /// services stop and the host is disposed. The cancellation it ends with is a normal end, not a failure.
    /// </summary>
    [Test]
    public async Task ARunThatHonoursItsToken_EndsBeforeTheHostStops()
    {
        var steps = new Steps();
        using var host = HostWith(steps);

        var running = RunInBackground(host, async (_, stopping) =>
        {
            try
            {
                await Task.Delay(Timeout.Infinite, stopping);
            }
            finally
            {
                steps.Add("run ended");
            }
        });
        await AskToStopAsync(host, steps);

        Assert.Multiple(() =>
        {
            Assert.That(TryWaitForTheEnd(running), Is.True, "the run ended when it was cancelled");
            Assert.That(running.IsCompletedSuccessfully, Is.True, "the stop's cancellation is a normal end");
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
            // Most of the grace, with room left for a slow machine.
            Thread.Sleep(Grace * 3 / 5);
            steps.Add("run ended");
        });
        await AskToStopAsync(host, steps);

        Assert.Multiple(() =>
        {
            Assert.That(TryWaitForTheEnd(running), Is.True);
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
                Assert.That(TryWaitForTheEnd(running), Is.True, "the host's run returned after the grace");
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
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var running = RunInBackground(host, async (_, stopping) =>
        {
            await Task.Delay(Timeout.Infinite, stopping).ContinueWith(_ => { });
            await Task.WhenAny(release.Task, Task.Delay(Grace * 4));
            steps.Add("run ended");
        });
        await AskToStopAsync(host, steps);
        bool finishedBeforeTheRun = TryWaitForTheEnd(running) && !steps.All.Contains("run ended");
        release.SetResult();

        Assert.That(finishedBeforeTheRun, Is.True, "the host stopped without waiting for the late run");
    }

    /// <summary>
    /// A run left behind is said in the log, and so is its failure when it fails after the host has stopped, so
    /// neither passes unseen: the log says it exceeded the grace period and is being abandoned.
    /// </summary>
    [Test]
    [NonParallelizable]
    public async Task ARunLeftBehind_AndItsLateFailure_AreLogged()
    {
        TextWriter original = Console.Error;
        var stderr = new StringWriter();
        Console.SetError(stderr);
        using var release = new ManualResetEventSlim();
        try
        {
            AgentLogging.Configure(null);
            var steps = new Steps();
            using var host = HostWith(steps);

            var running = RunInBackground(host, (_, _) =>
            {
                release.Wait();
                throw new InvalidOperationException("the late run broke");
            });
            await AskToStopAsync(host, steps);
            TryWaitForTheEnd(running);
            string atTheStop = stderr.ToString();
            release.Set();
            await WaitUntilAsync(() => stderr.ToString().Contains("the late run broke"));

            Assert.Multiple(() =>
            {
                Assert.That(atTheStop, Does.Contain("so the host stops without it"));
                Assert.That(stderr.ToString(), Does.Contain("failed afterwards").And.Contain("the late run broke"));
            });
        }
        finally
        {
            release.Set();
            Console.SetError(original);
            AgentLogging.Configure(null);
        }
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

    /// <summary>Waits up to ten seconds for the host's run to return, and says whether it did.</summary>
    private static bool TryWaitForTheEnd(Task running)
    {
        try
        {
            return running.Wait(TimeSpan.FromSeconds(10));
        }
        catch (AggregateException)
        {
            // It returned, by failing; a test that cares asks the task how.
            return true;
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
    private static IHost HostWith(Steps steps)
    {
        var builder = Host.CreateApplicationBuilder([]);
        builder.AddLouisAgent(agent => agent.Audit(InMemoryAuditSink.Shared),
            (catalog, services, _) =>
                AgentHost.Build(new CoreSettings(TestPaths.Agent(), new LlmSettings(), new EngineLimits()),
                    new NoModelFactory(), catalog,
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

        /// <summary>Every step so far, in order.</summary>
        public string[] All
        {
            get
            {
                lock (_gate) return [.. _steps];
            }
        }

        /// <summary>Writes a step down.</summary>
        public void Add(string step)
        {
            lock (_gate) _steps.Add(step);
        }
    }

    /// <summary>A hosted service that writes down its start and its stop.</summary>
    private sealed class RecordingService(Steps steps) : IHostedService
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

    /// <summary>Something the host holds, which writes down when it is disposed.</summary>
    private sealed class RecordingResource(Steps steps) : IDisposable
    {
        /// <summary>Writes down that it was disposed.</summary>
        public void Dispose() => steps.Add("dispose");
    }

    /// <summary>A model that is never asked.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        /// <summary>The fake model.</summary>
        public IChatClient Create(LlmOptions options) => new FakeChatClient();
    }
}
