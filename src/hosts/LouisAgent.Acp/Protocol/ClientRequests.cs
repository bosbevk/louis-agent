using System.Collections.Concurrent;
using System.Text.Json;

namespace LouisAgent.Acp.Protocol;

/// <summary>
/// The server's own requests to Rider, each awaited until Rider's reply names its id: the read loop hands every reply
/// here, and the request that waits for it takes its result. A request whose wait is cancelled, or whose reply is an
/// error, has no result.
/// </summary>
internal sealed class ClientRequests(JsonRpcWriter writer)
{
    /// <summary>The requests waiting for their reply, by their id.</summary>
    private readonly ConcurrentDictionary<string, TaskCompletionSource<JsonElement?>> _waiting = new();

    /// <summary>Sends the request and waits for its reply's result; none when cancelled or refused.</summary>
    public async Task<JsonElement?> AskAsync(string method, object parameters, CancellationToken cancellationToken)
    {
        string id = $"agent_{Guid.NewGuid():N}";
        var reply = new TaskCompletionSource<JsonElement?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _waiting[id] = reply;
        try
        {
            await writer.WriteRequestAsync(id, method, parameters, cancellationToken);
            await using var cancelled = cancellationToken.Register(() => reply.TrySetResult(null));
            return await reply.Task;
        }
        finally
        {
            _waiting.TryRemove(id, out _);
        }
    }

    /// <summary>
    /// Takes the line when it is a reply to one of the server's requests, and gives the request its result; whether
    /// the line was a reply, so the read loop leaves it.
    /// </summary>
    public bool TryAnswer(JsonElement line)
    {
        if (line.ValueKind != JsonValueKind.Object) return false;
        // A request or a notification of Rider's has a method; a reply never does.
        if (line.TryGetProperty("method", out _)) return false;
        if (!line.TryGetProperty("id", out var id)) return false;
        // The server's own ids are strings, so a reply with a number answers nothing of ours.
        if (id.ValueKind != JsonValueKind.String) return false;

        if (_waiting.TryGetValue(id.GetString()!, out var reply))
            reply.TrySetResult(line.TryGetProperty("result", out var result) ? result.Clone() : null);
        return true;
    }
}
