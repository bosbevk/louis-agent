using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Core.Hosting.Builder;

/// <summary>
/// How a console host runs the host the builder made (F140.1): it starts the host, runs its chat or its protocol on
/// the host's context, then stops the host and disposes it.
/// </summary>
/// <remarks>
/// Louis's pick C2 of #604's review, over only rewording the docs and over moving MCP's server onto the same host now.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class AgentHostRun
{
    /// <summary>
    /// Starts the host, runs <paramref name="run"/> on its context, then stops and disposes the host.
    /// </summary>
    public static async Task RunAgentAsync(this IHost host, Func<AgentHostContext, Task> run)
    {
        // Started first, so a hosted service a part registers is running before the context is asked for.
        await host.StartAsync();
        try
        {
            // The run ends on its own, or when the host is asked to stop, as a SIGTERM asks it: the chat doesn't watch
            // the host, so the host's stop is what ends it, and the stop and the dispose below still follow.
            var stopping = Task.Delay(Timeout.Infinite,
                host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping);
            var context = host.Services.GetRequiredService<AgentHostContext>();
            // Started off this thread: a console read blocks before it hands back a task, and the stop must still be
            // watched while it does.
            var running = Task.Run(() => run(context));
            await Task.WhenAny(running, stopping);
            if (running.IsCompleted)
                await running;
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
