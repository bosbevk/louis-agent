using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Mcp.Messages;
using LouisAgent.Core.Mcp.Messages.Holes.Connecting;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace LouisAgent.Core.Mcp.Connecting;

/// <summary>
/// One opened client of a server, shared by whoever needs the server. It is born with its opener as its first user,
/// and once let go it takes no new one and ends after its last one has left.
/// </summary>
internal sealed class OpenedClient(string server, McpClient client)
{
    /// <summary>The most pages one list may have; a server that still has a next one is looping, not listing.</summary>
    private const int MostPages = 32;

    /// <summary>Guards the count of users and whether it was let go, which change together.</summary>
    private readonly Lock _lock = new();

    private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _users = 1;
    private bool _isLetGo;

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
