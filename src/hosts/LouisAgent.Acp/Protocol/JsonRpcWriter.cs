using System.Text.Json;
using LouisAgent.Acp.Protocol.Envelopes;

namespace LouisAgent.Acp.Protocol;

/// <summary>
/// Stdout is a protocol: one JSON-RPC message per line, written under a lock and flushed, whether a reply, a
/// notification or a request of the server's own.
/// </summary>
/// <remarks>
/// A reply handed a token that is already cancelled, as one decided after the host's stop is, is still written, on a
/// short token of its own, so Rider is told how its request ended; only the wait for the pipe is bounded.
/// </remarks>
/// <param name="output">Stdout, or a test's writer.</param>
internal sealed class JsonRpcWriter(TextWriter output)
{
    /// <summary>The protocol's version, on every message.</summary>
    private const string Version = "2.0";

    /// <summary>
    /// How long any message handed a cancelled token may still wait for the pipe, a prompt's last reply above all:
    /// long enough for one line, and shorter than core's <c>AgentHostRun.ShutdownGrace</c>, five seconds today, so the
    /// server can still end inside the host's grace.
    /// </summary>
    private static readonly TimeSpan LastReplyWindow = TimeSpan.FromSeconds(2);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    /// <summary>Answers a request with its result.</summary>
    public Task WriteResultAsync(JsonElement? id, object result, CancellationToken cancellationToken)
    {
        var reply = new JsonRpcResult(Version, id, result);
        return WriteAsync(reply, cancellationToken);
    }

    /// <summary>Answers a request with a failure: its code and its message.</summary>
    public Task WriteErrorAsync(JsonElement? id, int code, string message, CancellationToken cancellationToken)
    {
        var failure = new JsonRpcFailure(code, message);
        var reply = new JsonRpcError(Version, id, failure);
        return WriteAsync(reply, cancellationToken);
    }

    /// <summary>A request of the server's own to Rider, whose reply names this id.</summary>
    public Task WriteRequestAsync(string id, string method, object parameters, CancellationToken cancellationToken)
    {
        var request = new JsonRpcRequest(Version, id, method, parameters);
        return WriteAsync(request, cancellationToken);
    }

    /// <summary>Tells the client something, with no id, since nothing answers a notification.</summary>
    public Task WriteNotificationAsync(string method, object parameters, CancellationToken cancellationToken)
    {
        var notification = new JsonRpcNotification(Version, method, parameters);
        return WriteAsync(notification, cancellationToken);
    }

    /// <summary>
    /// Writes one message as one line, under the lock, and flushes it. A message handed a cancelled token is written
    /// on a short token of its own instead.
    /// </summary>
    private async Task WriteAsync(object message, CancellationToken cancellationToken)
    {
        string json = JsonSerializer.Serialize(message, JsonOptions);
        using var lastReply = cancellationToken.IsCancellationRequested
            ? new CancellationTokenSource(LastReplyWindow)
            : null;
        var token = lastReply?.Token ?? cancellationToken;

        await _writeLock.WaitAsync(token);
        try
        {
            await output.WriteLineAsync(json.AsMemory(), token);
            await output.FlushAsync(token);
        }
        finally
        {
            _writeLock.Release();
        }
    }
}
