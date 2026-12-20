using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Connecting.Clients;

/// <summary>
/// One opened client of a server, shared by whoever needs the server. It is born with its opener as its first user,
/// and once let go it takes no new one and ends after its last one has left.
/// </summary>
/// <param name="server">The server's name, for a message.</param>
/// <param name="client">The SDK's client, which is ended here and nowhere else.</param>
/// <param name="limits">The limits the server keeps to.</param>
/// <param name="clock">The clock the news of a stop has its limit on.</param>
internal sealed class OpenedClient(string server, McpClient client, McpServerLimits limits, TimeProvider clock)
{
    /// <summary>The most pages one list may have; a server that still has a next one is looping, not listing.</summary>
    private const int MostPages = 32;

    /// <summary>Guards the count of users and whether it was let go, which change together.</summary>
    private readonly Lock _lock = new();

    private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _users = 1;
    private bool _isLetGo;

    /// <summary>The version the server gives itself, in its own words, or nothing when it gave none.</summary>
    public string? Version => client.ServerInfo?.Version;

    /// <summary>Takes a place as a user, unless it was let go.</summary>
    public bool TryEnter()
    {
        lock (_lock)
        {
            if (_isLetGo) return false;

            _users++;
            return true;
        }
    }

    /// <summary>Gives a user's place back.</summary>
    public void Leave()
    {
        lock (_lock)
        {
            _users--;
            if (!_isLetGo || _users > 0) return;
        }

        _ = EndAsync();
    }

    /// <summary>Lets it go, and gives what ends once its last user has left and its session was ended.</summary>
    public Task LetGo()
    {
        lock (_lock)
        {
            bool isEndedElsewhere = _isLetGo || _users > 0;
            _isLetGo = true;
            if (isEndedElsewhere) return _ended.Task;
        }

        _ = EndAsync();
        return _ended.Task;
    }

    /// <summary>The server's whole list of tools, but for one whose own headers are declared wrong.</summary>
    /// <exception cref="InvalidDataException">The list has more pages than one may have.</exception>
    public async Task<IReadOnlyList<Tool>> ListAsync(CancellationToken cancellationToken)
    {
        // Page by page here and not by the SDK's own whole list: that one follows a next page for ever, and forgets
        // every tool's headers while it reads, which a call made in that moment would go without.
        List<Tool> tools = [];
        var asked = new ListToolsRequestParams();
        for (int page = 0; page < MostPages; page++)
        {
            ListToolsResult answer = await client.ListToolsAsync(asked, cancellationToken);
            tools.AddRange(answer.Tools.Where(IsTaken));
            if (answer.NextCursor is null) return tools;

            asked.Cursor = answer.NextCursor;
        }

        var tooMany = new ListHasTooManyPagesHoles(server, MostPages);
        throw new InvalidDataException(MessageText.Format(McpServersErrorMessage.ListHasTooManyPages, tooMany));
    }

    /// <summary>What a tool answered, by the server's own name for it. A stop of the call stops the tool.</summary>
    public Task<CallToolResult> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments,
        CancellationToken cancellationToken)
    {
        var call = new CallToolRequestParams
        {
            Name = tool,
            Arguments = arguments.ToDictionary(argument => argument.Key, argument => JsonOf(argument.Value)),
        };
        return SendAsync<CallToolRequestParams, CallToolResult>(RequestMethods.ToolsCall, call, cancellationToken);
    }

    /// <summary>What the server holds at this address. A stop of the read stops it at the server too.</summary>
    /// <exception cref="ResourceNotFoundException">The server has nothing at that address.</exception>
    public async Task<ReadResourceResult> ReadAsync(string uri, CancellationToken cancellationToken)
    {
        var read = new ReadResourceRequestParams { Uri = uri };
        try
        {
            return await SendAsync<ReadResourceRequestParams, ReadResourceResult>(RequestMethods.ResourcesRead, read,
                cancellationToken);
        }
        catch (McpProtocolException failure) when (ResourceNotFoundException.IsSaidBy(failure))
        {
            throw new ResourceNotFoundException(server, failure);
        }
    }

    /// <summary>Sends a request and gives its answer; a stop of it is told to a server that keeps a session.</summary>
    private async Task<TResult> SendAsync<TParameters, TResult>(string method, TParameters sent,
        CancellationToken cancellationToken) where TParameters : notnull where TResult : notnull
    {
        // The request gets its id here and not from the SDK, which keeps its own to itself: a stop has to name it.
        var id = new RequestId(Guid.NewGuid().ToString("N"));
        try
        {
            return await client.SendRequestAsync<TParameters, TResult>(method, sent, requestId: id,
                cancellationToken: cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The caller is stopped at once, and isn't kept for the server to hear of it.
            _ = TellOfStopAsync(id);
            throw;
        }
    }

    /// <summary>An argument as the model wrote it, or one made here as MCP writes it.</summary>
    private static JsonElement JsonOf(object? argument) =>
        argument is JsonElement written
            ? written
            : JsonSerializer.SerializeToElement(argument, McpJsonUtilities.DefaultOptions);

    /// <summary>
    /// Tells a server that keeps a session that a call was stopped, within the connect limit. One without sessions
    /// knows by the connection that closed, which to the others means nothing.
    /// </summary>
    private async Task TellOfStopAsync(RequestId call)
    {
        if (client.SessionId is null || !TryEnter()) return;

        try
        {
            using var limit = new CancellationTokenSource(limits.ConnectTimeout, clock);
            var stopped = new CancelledNotificationParams { RequestId = call };
            await client.SendNotificationAsync(NotificationMethods.CancelledNotification, stopped,
                cancellationToken: limit.Token);
        }
        catch (Exception)
        {
            // The caller has gone, so there is nobody to tell that the server didn't hear it.
        }
        finally
        {
            Leave();
        }
    }

    /// <summary>
    /// Whether the client takes this tool, and so knows which of its arguments travel as headers. MCP has a client
    /// leave out a tool that declares them wrong.
    /// </summary>
    private bool IsTaken(Tool tool)
    {
        try
        {
            client.AddKnownTools([tool]);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Ends the client and its session.</summary>
    private async Task EndAsync()
    {
        try
        {
            await client.DisposeAsync();
        }
        catch (Exception)
        {
            // Nobody uses it any more, and its server may be gone: a goodbye that fails has nobody to tell.
        }
        finally
        {
            _ended.SetResult();
        }
    }
}
