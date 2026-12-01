using System.Runtime.InteropServices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Core.Hosting.Builder;

/// <summary>
/// A console host's lifetime, which leaves Ctrl+C to the chat and still stops gracefully on SIGTERM. .NET's own
/// console lifetime takes Ctrl+C and only marks the host as stopping, so a chat at its prompt would no longer end on
/// it; this one takes SIGTERM, and on Windows SIGQUIT, which is Ctrl+Break there, asks the host to stop, and holds the
/// process back until it has. On Unix SIGQUIT keeps its own default, to end the process with a core dump where the
/// system's core limit allows one, which a hung process is diagnosed with. That departs from .NET's own console
/// lifetime, which takes SIGQUIT on every platform but WASI.
/// </summary>
/// <remarks>
/// A console-specific lifetime a console host names with <c>agent.Console()</c> before <c>Build()</c>, rather than a
/// chat that ends when the host stops or hosted services started by hand. The normal host start and stop, and their
/// lifetime events, are untouched. Never set for every host in <c>AddLouisAgent</c>: a web host keeps .NET's
/// lifetime, which Docker's graceful stop relies on.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
/// <seealso href="https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.posixsignalregistration">PosixSignalRegistration</seealso>
public sealed class ConsoleOwnedLifetime : IHostLifetime, IDisposable
{
    /// <summary>
    /// How long the handler waits for the host to stop where the process ends on its return: the host's limit, by
    /// default .NET's own for a host's shutdown.
    /// </summary>
    private readonly TimeSpan _shutdownTimeout;

    private readonly IHostApplicationLifetime _application;
    private readonly Func<PosixSignal, Action<PosixSignalContext>, IDisposable> _register;
    private readonly bool _onWindows;
    private readonly List<IDisposable> _registrations = [];

    /// <summary>Takes the host's stop signals from the operating system, waiting as long as the host's limit.</summary>
    public ConsoleOwnedLifetime(IHostApplicationLifetime application, CoreSettings settings)
        : this(application, PosixSignalRegistration.Create, OperatingSystem.IsWindows(),
            settings.Limits.Host.ShutdownTimeout)
    {
    }

    /// <summary>
    /// Takes the host's stop signals through <paramref name="register"/>, so a test can see which. With
    /// <paramref name="onWindows"/> it takes SIGQUIT, Ctrl+Break there, too, and the handler waits for the host to
    /// stop, since the process ends as soon as the handler returns, at most <paramref name="shutdownTimeout"/>, today's
    /// thirty seconds when none is given.
    /// </summary>
    internal ConsoleOwnedLifetime(IHostApplicationLifetime application,
        Func<PosixSignal, Action<PosixSignalContext>, IDisposable> register, bool onWindows = false,
        TimeSpan? shutdownTimeout = null)
    {
        _application = application;
        _register = register;
        _onWindows = onWindows;
        _shutdownTimeout = shutdownTimeout ?? new HostLimits().ShutdownTimeout;
    }

    /// <summary>
    /// The signals that stop this console host: SIGTERM, and SIGQUIT on Windows alone. SIGINT, Ctrl+C, is the chat's
    /// and never among them.
    /// </summary>
    private PosixSignal[] StopSignals =>
        _onWindows ? [PosixSignal.SIGTERM, PosixSignal.SIGQUIT] : [PosixSignal.SIGTERM];

    /// <inheritdoc/>
    public Task WaitForStartAsync(CancellationToken cancellationToken)
    {
        foreach (var signal in StopSignals)
            _registrations.Add(_register(signal, OnStopSignal));
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var registration in _registrations)
            registration.Dispose();
        _registrations.Clear();
    }

    /// <summary>
    /// Asks the host to stop, and holds the process back, so the host stops its services and is disposed first.
    /// </summary>
    private void OnStopSignal(PosixSignalContext context)
    {
        context.Cancel = true;
        _application.StopApplication();

        // Where the process ends as soon as this returns, wait until the host has stopped, or the timeout.
        if (_onWindows)
            _application.ApplicationStopped.WaitHandle.WaitOne(_shutdownTimeout);
    }
}
