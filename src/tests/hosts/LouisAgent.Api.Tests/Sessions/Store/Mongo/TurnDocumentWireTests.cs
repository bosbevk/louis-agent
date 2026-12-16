using System.Net;
using System.Text;
using System.Text.Json;
using Anthropic;
using Anthropic.Core;
using LouisAgent.Api.Sessions.Store.Mongo;
using LouisAgent.Api.Sessions.Store.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Tests.Sessions.Store.Mongo;

/// <summary>
/// A chat read back from a saved turn sends the model the same request body as the chat did the first time, failed
/// and multi-line plain-text results included (ADR 0008), checked on the body the Anthropic adapter writes to a stub of
/// the API; no model call.
/// </summary>
public class TurnDocumentWireTests
{
    /// <summary>A Messages API reply, which the checks ignore.</summary>
    private const string Reply = """
                                 {"id":"msg_1","type":"message","role":"assistant","model":"claude-haiku-5-5",
                                  "content":[{"type":"text","text":"ok"}],"stop_reason":"end_turn","stop_sequence":null,
                                  "usage":{"input_tokens":10,"output_tokens":2}}
                                 """;

    /// <summary>A turn whose three tools ran: one failed, one answered text, one answered JSON.</summary>
    private static List<ChatMessage> ToolsRan() =>
    [
        new(ChatRole.User, "run them"),
        new(ChatRole.Assistant,
        [
            new FunctionCallContent("call_failed", "write"),
            new FunctionCallContent("call_plain", "read"),
            new FunctionCallContent("call_json", "count"),
        ]),
        new(ChatRole.Tool,
        [
            new FunctionResultContent("call_failed", "Error: the \"disk\" is full\nretry later")
                { Exception = new InvalidOperationException("the disk is full") },
            new FunctionResultContent("call_plain", "line one\nline \"two\""),
            new FunctionResultContent("call_json", JsonDocument.Parse("""{"count":2}""").RootElement.Clone()),
        ]),
    ];

    /// <summary>The body the adapter sends for a history, and nothing else is read from the stub.</summary>
    private static async Task<string> BodySentFor(IEnumerable<ChatMessage> history)
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(Reply, Encoding.UTF8, "application/json"),
        });
        var options = new ClientOptions { ApiKey = "test", HttpClient = new HttpClient(handler) };
        var anthropic = new AnthropicClient(options);

        await anthropic.AsIChatClient("claude-haiku-5-5", 1024)
            .GetResponseAsync(history.Append(new ChatMessage(ChatRole.User, "and now?")));

        return handler.Requests.Single().Body!;
    }

    /// <summary>The request after a round trip through a saved turn is the request before it.</summary>
    [Test]
    public async Task AHistoryReadBack_SendsTheSameRequest()
    {
        var turn = new StoredTurn(1, DateTimeOffset.UnixEpoch, ToolsRan(), new Dictionary<string, string>(), null);

        string before = await BodySentFor(turn.Messages);
        string after = await BodySentFor(TurnDocument.Of("sess_w", turn).ToStored().Messages);

        Assert.That(after, Is.EqualTo(before));
    }
}
