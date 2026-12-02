using System.Runtime.InteropServices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Core.Tests.Hosting.Builder;

/// <summary>
/// A console host's lifetime leaves Ctrl+C to the chat and still stops gracefully on SIGTERM:
/// <c>agent.Console()</c> registers it before the host is built, it takes SIGTERM and never SIGINT, a SIGTERM asks
/// the host to stop, which ends the run and stops the host in the normal way, and the host is waited for only as
/// long as its limit.
/// </summary>
public class ConsoleOwnedLifetimeTests
{
    /// <summary><c>agent.Console()</c> is the host's lifetime, in place of .NET's console one.</summary>
    [Test]
    public void TheConsolePart_IsTheHostsLifetime()
    {
        var builder = Host.CreateApplicationBuilder([]);
        builder.AddLouisAgent(agent => agent.Console());

        using var host = builder.Build();

        Assert.That(host.Services.GetRequiredService<IHostLifetime>(), Is.TypeOf<ConsoleOwnedLifetime>());
    }

    /// <summary>
    /// It takes SIGTERM, so Docker can stop it gracefully, and never SIGINT, which is the chat's Ctrl+C.
    /// </summary>
    [Test]
    public async Task TheLifetime_TakesSigterm_AndNeverSigint()
    {
        var taken = new List<PosixSignal>();
        using var lifetime = new ConsoleOwnedLifetime(new StubLifetime(), (signal, _) =>
        {
            taken.Add(signal);
            return new Nothing();
        }, onWindows: false, new HostLimits());

        await lifetime.WaitForStartAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(taken, Does.Contain(PosixSignal.SIGTERM));
            Assert.That(taken, Does.Not.Contain(PosixSignal.SIGINT));
            Assert.That(taken, Does.Not.Contain(PosixSignal.SIGQUIT), "off Windows, SIGQUIT keeps its core dump");
        });
    }

    /// <summary>
    /// On Windows it takes SIGQUIT too, which is Ctrl+Break there, and still never SIGINT.
    /// </summary>
    [Test]
    public async Task OnWindows_TheLifetimeTakesSigquit_ForCtrlBreak()
    {
        var taken = new List<PosixSignal>();
        using var lifetime = new ConsoleOwnedLifetime(new StubLifetime(), (signal, _) =>
        {
            taken.Add(signal);
            return new Nothing();
        }, onWindows: true, new HostLimits());

        await lifetime.WaitForStartAsync(CancellationToken.None);

        Assert.That(taken, Is.EquivalentTo(new[] { PosixSignal.SIGTERM, PosixSignal.SIGQUIT }));
    }

    /// <summary>A SIGTERM asks the host to stop, and holds the process back so the host can stop gracefully.</summary>
    [Test]
    public async Task ASigterm_AsksTheHostToStop_Gracefully()
    {
        var application = new StubLifetime();
        Action<PosixSignalContext>? onSigterm = null;
        using var lifetime = new ConsoleOwnedLifetime(application, (signal, handler) =>
        {
            if (signal == PosixSignal.SIGTERM) onSigterm = handler;
            return new Nothing();
        }, onWindows: false, new HostLimits());
        await lifetime.WaitForStartAsync(CancellationToken.None);

        var context = new PosixSignalContext(PosixSignal.SIGTERM);
        onSigterm!(context);

        Assert.Multiple(() =>
        {
            Assert.That(application.StopAsked, Is.True, "the host is asked to stop");
            Assert.That(context.Cancel, Is.True, "the process waits for the host to stop");
        });
    }

    /// <summary>
    /// Where the process ends as soon as the handler returns, as on Windows, the handler waits until the host has
    /// stopped, so the host's stop and dispose run first.
    /// </summary>
    [Test]
    public async Task WhereTheProcessEndsOnReturn_TheHandlerWaitsForTheHostToStop()
    {
        var application = new StubLifetime();
        Action<PosixSignalContext>? onSigterm = null;
        using var lifetime = new ConsoleOwnedLifetime(application, (signal, handler) =>
        {
            if (signal == PosixSignal.SIGTERM) onSigterm = handler;
            return new Nothing();
        }, onWindows: true, new HostLimits());
        await lifetime.WaitForStartAsync(CancellationToken.None);

        var handling = Task.Run(() => onSigterm!(new PosixSignalContext(PosixSignal.SIGTERM)));
        var early = await Task.WhenAny(handling, Task.Delay(200));
        application.Stopped.Cancel();
        var late = await Task.WhenAny(handling, Task.Delay(TimeSpan.FromSeconds(10)));

        Assert.Multiple(() =>
        {
            Assert.That(early, Is.Not.SameAs(handling), "still waiting while the host stops");
            Assert.That(late, Is.SameAs(handling), "done once the host has stopped");
        });
    }

    /// <summary>A host that never stops is waited for only as long as the host's limit.</summary>
    [Test]
    public async Task AHostThatNeverStops_IsWaitedFor_OnlyTheHostsLimit()
    {
        var application = new StubLifetime();
        Action<PosixSignalContext>? onSigterm = null;
        var limits = new HostLimits { ShutdownTimeout = TimeSpan.FromMilliseconds(300) };
        using var lifetime = new ConsoleOwnedLifetime(application, (signal, handler) =>
        {
            if (signal == PosixSignal.SIGTERM) onSigterm = handler;
            return new Nothing();
        }, onWindows: true, limits);
        await lifetime.WaitForStartAsync(CancellationToken.None);

        var handling = Task.Run(() => onSigterm!(new PosixSignalContext(PosixSignal.SIGTERM)));
        var first = await Task.WhenAny(handling, Task.Delay(TimeSpan.FromSeconds(3)));

        Assert.That(first, Is.SameAs(handling), "the host's wait, not today's thirty seconds");
    }

    /// <summary>The application's lifetime, which notes when it is asked to stop.</summary>
    private sealed class StubLifetime : IHostApplicationLifetime
    {
        /// <summary>Cancelled when the test says the host has stopped.</summary>
        public CancellationTokenSource Stopped { get; } = new();

        /// <summary>Whether the host was asked to stop.</summary>
        public bool StopAsked { get; private set; }

        /// <summary>Never signalled here.</summary>
        public CancellationToken ApplicationStarted => CancellationToken.None;

        /// <summary>Never signalled here.</summary>
        public CancellationToken ApplicationStopping => CancellationToken.None;

        /// <summary>Signalled when the test says the host has stopped.</summary>
        public CancellationToken ApplicationStopped => Stopped.Token;

        /// <summary>Notes that the host was asked to stop.</summary>
        public void StopApplication() => StopAsked = true;
    }

    /// <summary>A registration with nothing to undo.</summary>
    private sealed class Nothing : IDisposable
    {
        /// <summary>Nothing to undo.</summary>
        public void Dispose()
        {
        }
    }
}
