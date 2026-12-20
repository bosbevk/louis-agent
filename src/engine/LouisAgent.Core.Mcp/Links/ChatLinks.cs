namespace LouisAgent.Core.Mcp.Links;

/// <summary>
/// The links one server gave one chat, each under the next handle, counted for the chat's life and never given twice.
/// At most the host's number are kept, a newer one pushing out the oldest, and each is forgotten after the host's time.
/// </summary>
/// <param name="server">The server's name, which every handle starts with.</param>
/// <param name="limits">The host's limits, of which how many links are kept and for how long.</param>
/// <param name="clock">The clock a link's time is kept and read on.</param>
internal sealed class ChatLinks(string server, McpServerLimits limits, TimeProvider clock)
{
    private readonly Lock _lock = new();

    /// <summary>The links still kept, oldest first.</summary>
    private readonly Queue<ServerLink> _kept = new();

    /// <summary>The number of the last handle given.</summary>
    private int _lastNumber;

    /// <summary>The name of the server that gave these links.</summary>
    public string Server { get; } = server;

    /// <summary>The name of the tool the model hands these links' handles to.</summary>
    public string Reader { get; } = ServerToolName.LinkReaderOf(server);

    /// <summary>
    /// The chat's next handle, for a file the server sent rather than a link it gave, so a name is never given twice.
    /// </summary>
    public string NextHandle()
    {
        lock (_lock) return ServerLink.HandleOf(Server, ++_lastNumber);
    }

    /// <summary>Keeps a link the server gave, under the next handle, and hands it back with that handle.</summary>
    /// <param name="uri">The address the server gave.</param>
    /// <param name="mimeType">The kind the server said it holds, when it said.</param>
    public ServerLink Keep(string uri, string? mimeType)
    {
        // The number, the keeping and the push-out are one step, so two links kept at once never share a handle.
        lock (_lock)
        {
            string handle = ServerLink.HandleOf(Server, ++_lastNumber);
            var link = new ServerLink(handle, uri, mimeType, clock.GetUtcNow());
            _kept.Enqueue(link);
            while (_kept.Count > limits.LinksKept) _kept.Dequeue();
            return link;
        }
    }

    /// <summary>
    /// The link kept under this handle, unless it was never given, was pushed out or is past its time.
    /// </summary>
    public ServerLink? Find(string handle)
    {
        DateTimeOffset now = clock.GetUtcNow();
        lock (_lock)
            return _kept.FirstOrDefault(link =>
                string.Equals(link.Handle, handle, StringComparison.Ordinal) &&
                !link.IsStale(now, limits.LinksLastFor));
    }
}
