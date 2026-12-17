using ModelContextProtocol.Client;

namespace LouisAgent.Core.Mcp.Connecting.Clients;

/// <summary>
/// The clients of one server that were let go and may still be ending, so nobody waits for a goodbye but the
/// connection, when it ends itself.
/// </summary>
internal sealed class EndingClients
{
    /// <summary>Guards what is still ending.</summary>
    private readonly Lock _lock = new();

    private readonly List<Task> _stillEnding = [];

    /// <summary>Lets a client go, which ends once its last user has left.</summary>
    public void LetGo(OpenedClient client) => KeepUntilEnded(client.LetGo());

    /// <summary>Leaves a client nobody waits for any more to end by itself, if it opens after all.</summary>
    public void LetGoUnopened(Task<McpClient> connecting) => KeepUntilEnded(EndUnusedAsync(connecting));

    /// <summary>Waits until every client that was let go has ended.</summary>
    public Task WaitAsync() => Task.WhenAll(TakeStillEnding());

    /// <summary>Waits for a client that is still connecting, and ends it if it opened.</summary>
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

    /// <summary>Keeps what is ending until it has.</summary>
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
}
