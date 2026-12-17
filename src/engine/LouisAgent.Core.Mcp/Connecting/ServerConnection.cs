using System.Net;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Connecting;

/// <summary>
/// The one way to one server, kept for the life of the process: it goes to the address the settings name and nowhere
/// else, opens a client when somebody needs the server, and opens another after the server was lost.
/// </summary>
internal sealed class ServerConnection : IAsyncDisposable
{
    /// <summary>How long a connection is used before a new one looks the server's name up again.</summary>
    private static readonly TimeSpan ConnectionsLastFor = TimeSpan.FromMinutes(2);

    private readonly string _server;
    private readonly McpServerLimits _limits;
    private readonly TimeProvider _clock;
    private readonly HttpClient _http;
    private readonly HttpClientTransport _transport;

    /// <summary>Held by the one who finds or opens the client, so two never open two.</summary>
    private readonly SemaphoreSlim _opening = new(1, 1);

    /// <summary>Stops whoever still uses the connection when it ends.</summary>
    private readonly CancellationTokenSource _closing = new();

    /// <summary>Guards the clients that are still ending.</summary>
    private readonly Lock _lock = new();

    private readonly List<Task> _stillEnding = [];
    private OpenedClient? _current;
    private bool _isDisposed;

    /// <summary>Prepares the way to a server, and sends nothing yet.</summary>
    /// <param name="server">The server's name in the settings, which every message here calls it by.</param>
    /// <param name="address">Its one address, checked as the host was composed.</param>
    /// <param name="limits">The limits it keeps to.</param>
    /// <param name="clock">The clock its limits run on.</param>
    public ServerConnection(string server, Uri address, McpServerLimits limits, TimeProvider clock)
    {
        _server = server;
        _limits = limits;
        _clock = clock;
        _http = BuildHttpClient(server, address, limits, clock);

        // Named for the server, since the SDK would name it by its address. No older way of talking, in which a server
        // names the address to post to, and no request that stands open to hear what it might say later.
        var options = new HttpClientTransportOptions
        {
            Endpoint = address,
            Name = server,
            TransportMode = HttpTransportMode.StreamableHttp,
            EnableStandaloneGetStream = false,
        };
        _transport = new HttpClientTransport(options, _http);
    }

    /// <summary>
    /// The client every request to the server goes through. It has no limit of its own, which would look the same as
    /// the sockets' connect limit, so that one alone means a connection was never made.
    /// </summary>
    internal static HttpClient BuildHttpClient(string server, Uri address, McpServerLimits limits,
        TimeProvider clock) =>
        new(new NamedAddressHandler(server, address, limits, clock, BuildSockets(limits)))
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };

    /// <summary>
    /// The sockets: straight to the server, with no redirect, proxy or cookie. They open no compressed reply, so the
    /// bytes that are counted are the bytes that are kept.
    /// </summary>
    internal static SocketsHttpHandler BuildSockets(McpServerLimits limits) => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.None,
        ConnectTimeout = limits.ConnectTimeout,
        PooledConnectionLifetime = ConnectionsLastFor,
    };

    /// <summary>The server's list of tools, whole, asked now and within the list limit.</summary>
    /// <exception cref="TimeoutException">The list wasn't whole in time.</exception>
    /// <exception cref="ObjectDisposedException">The connection ended.</exception>
    /// <exception cref="OperationCanceledException">The caller stopped it, and only then.</exception>
    public async Task<IReadOnlyList<Tool>> ListAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_closing.IsCancellationRequested, this);
        using var limit = new CancellationTokenSource(_limits.ListTimeout, _clock);
        using var stop =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token, _closing.Token);
        try
        {
            return await ListOnAClientAsync(stop.Token, cancellationToken);
        }
        catch (OperationCanceledException stopped) when (!cancellationToken.IsCancellationRequested)
        {
            // The caller didn't stop it, so it is told what did: a cancel would read as its own.
            ObjectDisposedException.ThrowIf(_closing.IsCancellationRequested, this);
            if (limit.IsCancellationRequested) throw TookTooLong(stopped);
            throw CutShort(stopped);
        }
    }

    /// <summary>Ends whatever still waits, then the client and its session, then the connections.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _isDisposed, true)) return;

        // Whoever was opening has been stopped, so the turn to open comes free. It is kept, so nobody opens after.
        await _closing.CancelAsync();
        await _opening.WaitAsync();

        if (_current is { } current) LetGo(current);
        await Task.WhenAll(TakeStillEnding());
        _http.Dispose();
    }

    /// <summary>Lists on the client that is open, or takes the list a new client was opened with.</summary>
    private async Task<IReadOnlyList<Tool>> ListOnAClientAsync(CancellationToken stop, CancellationToken caller)
    {
        (OpenedClient client, IReadOnlyList<Tool>? firstList) = await EnterAsync(stop);
        try
        {
            return firstList ?? await client.ListAsync(stop);
        }
        catch (Exception) when (!caller.IsCancellationRequested)
        {
            // Anything but the caller's own stop may mean the server was lost. Opening again costs a few short
            // requests, and a lost session that was kept would fail every one that follows.
            LetGo(client);
            throw;
        }
        finally
        {
            client.Leave();
        }
    }

    /// <summary>
    /// A client with the caller as a user, who must leave it: the one that is open, or a new one with its first list.
    /// </summary>
    private async Task<(OpenedClient Client, IReadOnlyList<Tool>? FirstList)> EnterAsync(CancellationToken stop)
    {
        await _opening.WaitAsync(stop);
        try
        {
            if (_current is { } current && current.TryEnter()) return (current, null);

            (OpenedClient client, IReadOnlyList<Tool> firstList) = await OpenAsync(stop);
            _current = client;
            return (client, firstList);
        }
        finally
        {
            _opening.Release();
        }
    }

    /// <summary>Opens a client and lists on it, so it knows every tool before it is asked to call one.</summary>
    private async Task<(OpenedClient Client, IReadOnlyList<Tool> FirstList)> OpenAsync(CancellationToken stop)
    {
        OpenedClient client = await ConnectAsync(stop);
        try
        {
            return (client, await client.ListAsync(stop));
        }
        catch
        {
            LetGo(client);
            client.Leave();
            throw;
        }
    }

    /// <summary>Connects a new client, and leaves one that isn't ready in time to end by itself.</summary>
    private async Task<OpenedClient> ConnectAsync(CancellationToken stop)
    {
        // The SDK's own limits are off, so the caller's alone decides: the one on its first message, once it ran out,
        // would send the server a second one.
        var options = new McpClientOptions
        {
            InitializationTimeout = Timeout.InfiniteTimeSpan,
            DiscoverProbeTimeout = Timeout.InfiniteTimeSpan,
            TimeProvider = _clock,
        };
        Task<McpClient> connecting = McpClient.CreateAsync(_transport, options, cancellationToken: stop);
        try
        {
            return new OpenedClient(_server, await connecting.WaitAsync(stop));
        }
        catch
        {
            // A client that fails says its goodbye before it says so, and the caller isn't kept for that.
            KeepUntilEnded(EndUnusedAsync(connecting));
            throw;
        }
    }

    /// <summary>Waits for a client nobody waits for any more, and ends it if it opened after all.</summary>
    private static async Task EndUnusedAsync(Task<McpClient> connecting)
    {
        try
        {
            await (await connecting).DisposeAsync();
        }
        catch (Exception)
        {
            // It never opened, as the caller was already told.
        }
    }

    /// <summary>Lets a client go, and keeps what ends with it.</summary>
    private void LetGo(OpenedClient client) => KeepUntilEnded(client.LetGo());

    /// <summary>Keeps what is ending until it has, so the connection can wait for it when it ends itself.</summary>
    private void KeepUntilEnded(Task ending)
    {
        lock (_lock)
        {
            _stillEnding.RemoveAll(earlier => earlier.IsCompleted);
            _stillEnding.Add(ending);
        }
    }

    /// <summary>Takes what is ending now, to wait for it.</summary>
    private Task[] TakeStillEnding()
    {
        lock (_lock) return [.. _stillEnding];
    }

    /// <summary>The list's own limit ran out.</summary>
    private TimeoutException TookTooLong(Exception stopped)
    {
        var tookTooLong = new ListTookTooLongHoles(_server, _limits.ListTimeout);
        return new TimeoutException(MessageText.Format(McpServersErrorMessage.ListTookTooLong, tookTooLong), stopped);
    }

    /// <summary>Something under the list stopped it: the connect limit, or a session that ended.</summary>
    private IOException CutShort(Exception stopped)
    {
        var cutShort = new ListCutShortHoles(_server);
        return new IOException(MessageText.Format(McpServersErrorMessage.ListCutShort, cutShort), stopped);
    }
}
