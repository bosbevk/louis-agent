using System.Diagnostics;
using System.Net;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Connecting.Acceptance;
using LouisAgent.Core.Mcp.Connecting.Clients;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Connecting;

/// <summary>
/// The one way to one server, kept for the life of the process: it goes to the address the settings name and nowhere
/// else, and opens a client when somebody needs the server, and another after it was lost. No call or read leaves while
/// the server's last list is refused.
/// </summary>
internal sealed class ServerConnection : IAsyncDisposable
{
    /// <summary>How long a connection is used before a new one looks the server's name up again.</summary>
    private static readonly TimeSpan ConnectionsLastFor = TimeSpan.FromMinutes(2);

    private readonly string _server;
    private readonly McpServerLimits _limits;
    private readonly TimeProvider _clock;
    private readonly HttpClient _http;
    private readonly OneSendTransport _transport;

    /// <summary>
    /// Held by the one who finds or opens the client, or hands a list over, so two never open two and lists are handed
    /// over in the order they came.
    /// </summary>
    private readonly SemaphoreSlim _opening = new(1, 1);

    /// <summary>Stops whoever still uses the connection when it ends.</summary>
    private readonly CancellationTokenSource _closing = new();

    private readonly EndingClients _ending = new();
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
        _transport = new OneSendTransport(server, new HttpClientTransport(options, _http));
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
    /// The sockets: straight to the server, with no redirect, proxy or cookie, and no header of our trace or its
    /// baggage. They open no compressed reply, so the bytes that are counted are the bytes that are kept.
    /// </summary>
    internal static SocketsHttpHandler BuildSockets(McpServerLimits limits) => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        // Not null, which would take the request out of our own trace too.
        ActivityHeadersPropagator = DistributedContextPropagator.CreateNoOutputPropagator(),
        AutomaticDecompression = DecompressionMethods.None,
        ConnectTimeout = limits.ConnectTimeout,
        PooledConnectionLifetime = ConnectionsLastFor,
    };

    /// <summary>The server's list of tools, whole, asked now and within the list limit.</summary>
    /// <param name="acceptance">Who is handed the list, before a call can use a client that was opened for it.</param>
    /// <param name="cancellationToken">The caller's stop.</param>
    /// <exception cref="TimeoutException">The list wasn't whole in time.</exception>
    /// <exception cref="ObjectDisposedException">The connection ended.</exception>
    /// <exception cref="OperationCanceledException">The caller stopped it, and only then.</exception>
    public Task<IReadOnlyList<Tool>> ListAsync(IToolsAcceptance acceptance, CancellationToken cancellationToken) =>
        AskAsync((client, firstList, stop) =>
                firstList is null ? ListAgainAsync(client, acceptance, stop) : Task.FromResult(firstList),
            acceptance, _limits.ListTimeout, cancellationToken);

    /// <summary>
    /// What the server's tool answered, one that says it failed included, within the call limit: opening a connection
    /// counts towards it.
    /// </summary>
    /// <param name="tool">The server's own name for it.</param>
    /// <param name="arguments">Its arguments, as the model wrote them.</param>
    /// <param name="acceptance">
    /// Whether the server's tools are still the accepted ones; it is handed the list of a client this call opens.
    /// </param>
    /// <param name="cancellationToken">The caller's stop, which stops the tool too.</param>
    /// <exception cref="ToolsNotAcceptedException">The last list was refused, so the call wasn't sent.</exception>
    /// <exception cref="ServerNotReachedException">No connection was made, so the tool did not run.</exception>
    /// <exception cref="TimeoutException">No answer came in time.</exception>
    /// <exception cref="ObjectDisposedException">The connection ended.</exception>
    /// <exception cref="OperationCanceledException">The caller stopped it, and only then.</exception>
    public Task<CallToolResult> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments,
        IToolsAcceptance acceptance, CancellationToken cancellationToken) =>
        SendOnceAsync((client, stop) => client.CallAsync(tool, arguments, stop), acceptance, cancellationToken);

    /// <summary>
    /// What the server holds at an address, read within the call limit: opening a connection counts towards it.
    /// </summary>
    /// <param name="uri">The address, as the server gave it.</param>
    /// <param name="acceptance">
    /// Whether the server's tools are still the accepted ones; it is handed the list of a client this read opens.
    /// </param>
    /// <param name="cancellationToken">The caller's stop, which stops the read at the server too.</param>
    /// <exception cref="ToolsNotAcceptedException">The last list was refused, so the read wasn't sent.</exception>
    /// <exception cref="ServerNotReachedException">No connection was made, so nothing was read.</exception>
    /// <exception cref="ResourceNotFoundException">The server has nothing at that address.</exception>
    /// <exception cref="TimeoutException">No answer came in time.</exception>
    /// <exception cref="ObjectDisposedException">The connection ended.</exception>
    /// <exception cref="OperationCanceledException">The caller stopped it, and only then.</exception>
    public Task<ReadResourceResult> ReadAsync(string uri, IToolsAcceptance acceptance,
        CancellationToken cancellationToken) =>
        SendOnceAsync((client, stop) => client.ReadAsync(uri, stop), acceptance, cancellationToken);

    /// <summary>Ends whatever still waits, then the client and its session, then the connections.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _isDisposed, true)) return;

        // Whoever was opening has been stopped, so the turn to open comes free. It is kept, so nobody opens after.
        await _closing.CancelAsync();
        await _opening.WaitAsync();

        if (_current is { } current) _ending.LetGo(current);
        await _ending.WaitAsync();
        _http.Dispose();
    }

    /// <summary>
    /// Sends a call or a read within the call limit, never while the server's last list is refused.
    /// </summary>
    private async Task<T> SendOnceAsync<T>(Func<OpenedClient, CancellationToken, Task<T>> send,
        IToolsAcceptance acceptance, CancellationToken caller)
    {
        // Before a client is opened, so a server whose tools were refused hears nothing at all.
        acceptance.ThrowIfRefused();

        return await AskAsync((client, _, stop) =>
        {
            // And as the last thing before it leaves, since the client may have come with another list.
            acceptance.ThrowIfRefused();
            return send(client, stop);
        }, acceptance, _limits.CallTimeout, caller);
    }

    /// <summary>
    /// Asks the server for something within a limit, the opening of a client included. The ask is handed the client,
    /// and the list it was opened with when it is new.
    /// </summary>
    private async Task<T> AskAsync<T>(Func<OpenedClient, IReadOnlyList<Tool>?, CancellationToken, Task<T>> ask,
        IToolsAcceptance acceptance, TimeSpan time, CancellationToken caller)
    {
        ObjectDisposedException.ThrowIf(_closing.IsCancellationRequested, this);
        using var limit = new CancellationTokenSource(time, _clock);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(caller, limit.Token, _closing.Token);
        try
        {
            return await AskAClientAsync(ask, acceptance, stop.Token, caller);
        }
        catch (OperationCanceledException stopped) when (!caller.IsCancellationRequested)
        {
            // The caller didn't stop it, so it is told what did: a cancel would read as its own.
            ObjectDisposedException.ThrowIf(_closing.IsCancellationRequested, this);
            if (limit.IsCancellationRequested) throw TookTooLong(time, stopped);
            throw CutShort(stopped);
        }
    }

    /// <summary>Asks on the client that is open, or on a new one, and lets go of one whose server was lost.</summary>
    private async Task<T> AskAClientAsync<T>(Func<OpenedClient, IReadOnlyList<Tool>?, CancellationToken, Task<T>> ask,
        IToolsAcceptance acceptance, CancellationToken stop, CancellationToken caller)
    {
        (OpenedClient client, IReadOnlyList<Tool>? firstList) = await EnterAsync(acceptance, stop);
        try
        {
            return await ask(client, firstList, stop);
        }
        catch (Exception failure) when (failure is not ToolsNotAcceptedException && !caller.IsCancellationRequested)
        {
            // Anything but a refused list or the caller's own stop may mean the server was lost. Opening again costs a
            // few short requests, and a lost session that was kept would fail every one that follows.
            _ending.LetGo(client);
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
    private async Task<(OpenedClient Client, IReadOnlyList<Tool>? FirstList)> EnterAsync(IToolsAcceptance acceptance,
        CancellationToken stop)
    {
        await _opening.WaitAsync(stop);
        try
        {
            if (_current is { } current && current.TryEnter()) return (current, null);

            (OpenedClient client, IReadOnlyList<Tool> firstList) = await OpenAsync(acceptance, stop);
            _current = client;
            return (client, firstList);
        }
        finally
        {
            _opening.Release();
        }
    }

    /// <summary>
    /// Opens a client and lists on it, so it knows every tool before it is asked to call one, and its list was handed
    /// over before anybody else has it.
    /// </summary>
    private async Task<(OpenedClient Client, IReadOnlyList<Tool> FirstList)> OpenAsync(IToolsAcceptance acceptance,
        CancellationToken stop)
    {
        OpenedClient client = await ConnectAsync(stop);
        try
        {
            IReadOnlyList<Tool> firstList = await client.ListAsync(stop);
            acceptance.Take(firstList, client.Version);
            return (client, firstList);
        }
        catch
        {
            _ending.LetGo(client);
            client.Leave();
            throw;
        }
    }

    /// <summary>Lists on a client that was open already, and hands the list over if it is still the newest.</summary>
    private async Task<IReadOnlyList<Tool>> ListAgainAsync(OpenedClient client, IToolsAcceptance acceptance,
        CancellationToken stop)
    {
        IReadOnlyList<Tool> list = await client.ListAsync(stop);
        await _opening.WaitAsync(stop);
        try
        {
            // A client that was opened meanwhile came with a newer list, which this one must not replace.
            if (_current == client) acceptance.Take(list, client.Version);
        }
        finally
        {
            _opening.Release();
        }

        return list;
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
            return new OpenedClient(_server, await connecting.WaitAsync(stop), _limits, _clock);
        }
        catch
        {
            // A client that fails says its goodbye before it says so, and the caller isn't kept for that.
            _ending.LetGoUnopened(connecting);
            throw;
        }
    }

    /// <summary>The ask's own limit ran out.</summary>
    private TimeoutException TookTooLong(TimeSpan limit, Exception stopped)
    {
        var tookTooLong = new AnswerTookTooLongHoles(_server, limit);
        return new TimeoutException(MessageText.Format(McpServersErrorMessage.AnswerTookTooLong, tookTooLong), stopped);
    }

    /// <summary>Something under the ask stopped it: the connect limit, or a session that ended.</summary>
    private IOException CutShort(Exception stopped)
    {
        var cutShort = new AnswerCutShortHoles(_server);
        return new IOException(MessageText.Format(McpServersErrorMessage.AnswerCutShort, cutShort), stopped);
    }
}
