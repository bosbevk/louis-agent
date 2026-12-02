using LouisAgent.Abstractions.Logging;
using LouisAgent.Core.Hosting.Builder.Messages;
using LouisAgent.Core.Hosting.Builder.Messages.Holes;
using LouisAgent.Core.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Hosting.Builder;

/// <summary>
/// How a console host runs the host the builder made (F140.1): it starts the host, runs its chat or its protocol on
/// the host's context, then stops the host and disposes it. When the host is asked to stop, the run is cancelled and
/// given a grace period to finish before the host stops (FX278).
/// </summary>
/// <remarks>
/// Louis's pick C2 of #604's review, over only rewording the docs and over moving MCP's server onto the same host now;
/// and his pick for FX278, cancel, join, then a bounded grace, over never disposing early (a SIGTERM could then hang
/// until SIGKILL) and over documenting the race: "graceful shutdown gets an opportunity to finish; it does not get
/// unlimited time". The run is handed <c>ApplicationStopping</c> itself, not a linked token: a linked one would only
/// wrap that one source, so nothing would be gained (his pick C2 of #605's review). The cancellation is cooperative.
/// A console read can't be interrupted by a token, so a run blocked on one is left behind once the grace is up, said
/// in the log, while the process goes on to end.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class AgentHostRun
{
    /// <summary>
    /// How long a run has to finish once the host is asked to stop: long enough for a reply to unwind at its next
    /// await, short enough that a container's stop stays well inside Docker's ten seconds before it kills.
    /// </summary>
    public static readonly TimeSpan ShutdownGrace = TimeSpan.FromSeconds(5);

    private static readonly ILogger Log = AgentLogging.LoggerFactory.CreateLogger(typeof(AgentHostRun));

    /// <summary>
    /// Starts the host, runs <paramref name="run"/> on its context with a token cancelled when the host is asked to
    /// stop, then stops and disposes the host.
    /// </summary>
    public static Task RunAgentAsync(this IHost host, Func<AgentHostContext, CancellationToken, Task> run) =>
        RunAgentAsync(host, run, ShutdownGrace);

    /// <summary>The same, with the grace period a test sets.</summary>
    internal static async Task RunAgentAsync(this IHost host, Func<AgentHostContext, CancellationToken, Task> run,
        TimeSpan grace)
    {
        // Started first, so a hosted service a part registers is running before the context is asked for.
        await host.StartAsync();
        try
        {
            var stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
            var context = host.Services.GetRequiredService<AgentHostContext>();
            // Started off this thread: a console read blocks before it hands back a task, and the stop must still be
            // watched while it does.
            var running = Task.Run(() => run(context, stopping));
            await Task.WhenAny(running, Task.Delay(Timeout.Infinite, stopping));

            // Asked to stop while the run goes on: it has been cancelled, and gets its grace to unwind.
            if (!running.IsCompleted && !await EndsWithinAsync(running, grace))
            {
                var abandoned = new RunAbandonedHoles(grace.TotalSeconds);
                Log.Log(LogLevel.Warning, BuilderLogMessage.RunAbandoned, abandoned);
                LogIfItFails(running);
                return;
            }

            await JoinAsync(running, stopping);
        }
        finally
        {
            // Stopped even when the run failed, and disposed even when stopping failed, so nothing leaks.
            try
            {
                await host.StopAsync();
            }
            finally
            {
                await DisposeAsync(host);
            }
        }
    }

    /// <summary>
    /// Waits at most the grace for the run to end. The grace's timer is cancelled as soon as the run ends, so none is
    /// left running, and the run's own failure is left for <see cref="JoinAsync"/> to see.
    /// </summary>
    private static async Task<bool> EndsWithinAsync(Task running, TimeSpan grace)
    {
        using var timer = new CancellationTokenSource();
        var graceOver = Task.Delay(grace, timer.Token);
        bool ended = await Task.WhenAny(running, graceOver) == running;
        await timer.CancelAsync();
        return ended;
    }

    /// <summary>
    /// Awaits a finished run: its failure reaches the caller, but a cancellation the stop asked for is a normal end.
    /// </summary>
    private static async Task JoinAsync(Task running, CancellationToken stopping)
    {
        try
        {
            await running;
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // The run stopped because the host asked it to.
        }
    }

    /// <summary>
    /// Keeps a run left behind from failing unseen: if it fails after the host has stopped, the log says so.
    /// </summary>
    private static void LogIfItFails(Task running) =>
        running.ContinueWith(
            failed => Log.Log(LogLevel.Warning, BuilderLogMessage.AbandonedRunFailed, exception: failed.Exception),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

    /// <summary>Disposes the host the way it prefers: asynchronously when it can, as .NET's own host does.</summary>
    private static async ValueTask DisposeAsync(IHost host)
    {
        if (host is IAsyncDisposable asynchronous)
        {
            await asynchronous.DisposeAsync();
            return;
        }

        host.Dispose();
    }
}
