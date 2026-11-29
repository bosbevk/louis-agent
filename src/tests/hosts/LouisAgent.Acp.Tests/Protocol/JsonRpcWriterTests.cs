using System.Text.Json;
using LouisAgent.Acp.Protocol;

namespace LouisAgent.Acp.Tests.Protocol;

/// <summary>
/// Stdout is a protocol (S, CL15): one JSON-RPC message per line, camelCase, a result or an error for a request's id, a
/// notification with no id, each flushed as it is written, and a reply decided after a stop still sent (FX278).
/// </summary>
public class JsonRpcWriterTests
{
    /// <summary>A result, an error and a notification, each one line of its own.</summary>
    [Test]
    public async Task AResult_AnError_AndANotification_EachOnOneLine()
    {
        var output = new StringWriter();
        var writer = new JsonRpcWriter(output);
        var session = new SessionReply("sess_1");
        var update = new SessionUpdate("sess_1", new UpdateKind("agent_message_chunk"));

        await writer.WriteResultAsync(Id(1), session, CancellationToken.None);
        await writer.WriteErrorAsync(Id(2), -32601, "Method not found: x", CancellationToken.None);
        await writer.WriteNotificationAsync("session/update", update, CancellationToken.None);

        Assert.That(output.ToString().ReplaceLineEndings("\n"), Is.EqualTo(
            """
            {"jsonrpc":"2.0","id":1,"result":{"sessionId":"sess_1"}}
            {"jsonrpc":"2.0","id":2,"error":{"code":-32601,"message":"Method not found: x"}}
            {"jsonrpc":"2.0","method":"session/update","params":{"sessionId":"sess_1","update":{"sessionUpdate":"agent_message_chunk"}}}

            """));
    }

    /// <summary>An error for a line that couldn't be read has no id.</summary>
    [Test]
    public async Task AParseError_HasNoId()
    {
        var output = new StringWriter();

        await new JsonRpcWriter(output).WriteErrorAsync(null, -32700, "Parse error", CancellationToken.None);

        Assert.That(output.ToString().TrimEnd(),
            Is.EqualTo("""{"jsonrpc":"2.0","id":null,"error":{"code":-32700,"message":"Parse error"}}"""));
    }

    /// <summary>
    /// A reply handed a token the stop has already cancelled is still written (Louis's pick C1 of #605's review): the
    /// server decided it, so Rider is told, and only the wait for the pipe is bounded.
    /// </summary>
    [Test]
    public async Task AReplyAfterTheStop_IsStillWritten()
    {
        var output = new StringWriter();
        var cancelled = new PromptReply("cancelled");

        await new JsonRpcWriter(output).WriteResultAsync(Id(3), cancelled, new CancellationToken(canceled: true));

        Assert.That(output.ToString().TrimEnd(),
            Is.EqualTo("""{"jsonrpc":"2.0","id":3,"result":{"stopReason":"cancelled"}}"""));
    }

    /// <summary>A request's id, as the server reads one.</summary>
    private static JsonElement Id(int id) => JsonDocument.Parse(id.ToString()).RootElement;

    /// <summary>A reply that names a session.</summary>
    private sealed record SessionReply(string SessionId);

    /// <summary>A session's update, as a notification carries it.</summary>
    private sealed record SessionUpdate(string SessionId, UpdateKind Update);

    /// <summary>What kind of update it is.</summary>
    private sealed record UpdateKind(string SessionUpdate);

    /// <summary>A prompt's reply, with why it stopped.</summary>
    private sealed record PromptReply(string StopReason);
}
