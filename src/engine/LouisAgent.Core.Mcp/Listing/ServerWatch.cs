using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Connecting;
using LouisAgent.Core.Mcp.Credentials;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Settings.Credentials;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Mcp.Listing;

/// <summary>
/// Asks every server for its list: all of them once before the host opens a chat, and then each by itself for as
/// long as the host runs. It owns the one connection to each server, and ends them with the host.
/// </summary>
/// <remarks>
/// A hosted service (Microsoft's <c>BackgroundService</c>) that has its first try in the host's starting phase: every
/// service's starting is over before any service starts, a web server among them, whatever order a program names
/// them in or whether they start at once.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/aspnet/core/fundamentals/host/hosted-services">Background tasks with hosted services in ASP.NET Core</seealso>
internal sealed class ServerWatch : BackgroundService, IHostedLifecycleService, IAsyncDisposable
{
    private readonly McpServerLimits _limits;
    private readonly TimeProvider _clock;
    private readonly IReadOnlyList<WatchedServer> _servers;

    /// <summary>How long each server is left alone after the first try, in the servers' order.</summary>
    private TimeSpan[] _firstWaits = [];

    /// <summary>Prepares a connection and a slot for each server, and asks nothing yet.</summary>
    /// <param name="servers">The servers, their settings checked.</param>
    /// <param name="tokens">The product's source of tokens, if it registered one.</param>
    /// <param name="limits">The limits they keep to, and how often each is asked.</param>
    /// <param name="turns">The host's limits of a turn, for the servers' tools.</param>
    /// <param name="clock">The clock every wait is measured on.</param>
    /// <param name="log">Where a person reads what became of a server.</param>
    public ServerWatch(McpServersOptions servers, IServerTokens? tokens, McpServerLimits limits, TurnLimits turns,
        TimeProvider clock, ILogger<ServerWatch> log)
    {
        _limits = limits;
        _clock = clock;
        _servers = [.. servers.Servers.Select(server => Prepare(server.Key, server.Value))];
        Slots = _servers.ToDictionary(server => server.Name, server => server.Slot);

        WatchedServer Prepare(string name, McpServerOptions settings)
        {
            // The pins were read at start, so each reads as one here; only a server marked for it is given the source.
            IReadOnlyList<CertificatePin> pins = [.. settings.Pins.Select((pin, place) => ReadPin(name, place, pin))];
            IServerTokens? itsTokens = settings.CarriesToken ? tokens : null;
            var connection = new ServerConnection(name, new Uri(settings.Address!), pins, itsTokens, limits, clock);
            return new WatchedServer(name, connection,
                new ServerSlot(name, settings, connection, limits, turns, clock, log));
        }
    }

    /// <summary>A pin the settings wrote, which the start checks read first, or words that name its key.</summary>
    /// <exception cref="FormatException">The text is no pin.</exception>
    private static CertificatePin ReadPin(string server, int place, string written)
    {
        if (CertificatePin.TryParse(written, out CertificatePin? pin)) return pin;

        string key = McpServersOptions.KeyOf(server, nameof(McpServerOptions.Pins));
        var unread = new PinNotReadHoles($"{key}:{place}");
        throw new FormatException(MessageText.Format(McpCredentialsErrorMessage.PinNotRead, unread));
    }

    /// <summary>The slot of each server, by its name.</summary>
    public IReadOnlyDictionary<string, ServerSlot> Slots { get; }

    /// <summary>
    /// Asks every server at once, and waits until each has answered or run out of its time; the host's stop ends it.
    /// </summary>
    public async Task StartingAsync(CancellationToken cancellationToken) =>
        _firstWaits = await Task.WhenAll(_servers.Select(server => AskAsync(server, cancellationToken)));

    /// <inheritdoc />
    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Ends the asking, and then the connections, so no ask is cut off and taken for a silence.</summary>
    public async ValueTask DisposeAsync()
    {
        // This asks it to stop; a host that was stopped has waited for it already.
        Dispose();
        if (ExecuteTask is { } asking) await asking.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        await Task.WhenAll(_servers.Select(server => server.Connection.DisposeAsync().AsTask()));
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.WhenAll(_servers.Zip(_firstWaits,
                (server, wait) => KeepAskingAsync(server, wait, stoppingToken)));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Its work is done. The host logs a cancelled service as a failed one when it ends without a stop.
        }
    }

    /// <summary>Asks one server again and again until the host stops.</summary>
    private async Task KeepAskingAsync(WatchedServer server, TimeSpan wait, CancellationToken stopping)
    {
        while (true)
        {
            await Task.Delay(wait, _clock, stopping);
            wait = await AskAsync(server, stopping);
        }
    }

    /// <summary>Asks one server for its list, and says how long it is then left alone.</summary>
    private async Task<TimeSpan> AskAsync(WatchedServer server, CancellationToken stopping)
    {
        try
        {
            // The connection hands the list to the slot itself, before any call can use the client it came on.
            await server.Connection.ListAsync(server.Slot, stopping);
            return _limits.ListAgainEvery;
        }
        catch (Exception why)
        {
            // Only the host's own stop ends the asking, and it is no silence; anything else is one.
            stopping.ThrowIfCancellationRequested();
            server.Slot.Missed(why);
            return _limits.AskAgainEvery;
        }
    }

    /// <summary>One server, with the one way to it and what it last said.</summary>
    private sealed record WatchedServer(string Name, ServerConnection Connection, ServerSlot Slot);
}
