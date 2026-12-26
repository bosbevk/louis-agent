using System.Net;
using System.Text;
using Anthropic;
using Anthropic.Core;
using LouisAgent.Core.Anthropic.Failures;
using LouisAgent.Core.Llm.Failures;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Anthropic.Tests.EndedEarly;

/// <summary>
/// A Claude stream stopped before its first words, through the real SDK's adapter and no network: its opening event
/// has already counted the prompt, so only the reply is left to a bound.
/// </summary>
public class StoppedStreamTests
{
    /// <summary>The stream's opening event as the API sends it, its cache writes split by lifetime.</summary>
    private const string Opening =
        """
        event: message_start
        data: {"type":"message_start","message":{"id":"msg_1","type":"message","role":"assistant","model":"claude-haiku-5-5","content":[],"stop_reason":null,"stop_sequence":null,"usage":{"input_tokens":10,"output_tokens":1,"cache_creation_input_tokens":248,"cache_read_input_tokens":5000,"cache_creation":{"ephemeral_5m_input_tokens":148,"ephemeral_1h_input_tokens":100}}}}


        """;

    /// <summary>Stops a stream once the API has sent <paramref name="sent"/>, and hands back the line it left.</summary>
    private static async Task<UsageRecord> LineStoppedAfterAsync(string sent)
    {
        using var stop = new CancellationTokenSource();
        var body = new StreamContent(new StalledStream(Encoding.UTF8.GetBytes(sent), stop));
        body.Headers.ContentType = new("text/event-stream");
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = body });
        var settings = new ClientOptions
        {
            ApiKey = "test",
            HttpClient = new HttpClient(handler),
        };
        var retrying = new RetryingChatClient(
            new AnthropicClient(settings).AsIChatClient("claude-haiku-5-5", 1024), new AnthropicFailures(), 2);
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(retrying, sink, mapper: new AnthropicUsageMapper());
        var options = new ChatOptions { MaxOutputTokens = 900 };

        Assert.CatchAsync<OperationCanceledException>(async () =>
            await client.GetStreamingResponseAsync("hi", options, stop.Token).ToListAsync());

        return sink.Records.Single();
    }

    /// <summary>The prompt's counts are the provider's own, and the reply's the longest it was allowed.</summary>
    [Test]
    public async Task StoppedAfterItsOpening_ThePromptIsCounted()
    {
        var line = await LineStoppedAfterAsync(Opening);

        Assert.Multiple(() =>
        {
            Assert.That(line.Most, Is.EqualTo(new UsageTokens(10, 248, 5_000, 900, null, CacheWrite1h: 100)));
            Assert.That(line.Tokens, Is.EqualTo(new UsageTokens(null, null, null, null, null)), "never a count");
            Assert.That(line.Model, Is.EqualTo("claude-haiku-5-5"));
        });
    }

    /// <summary>Stopped before the opening came, the prompt is a bound too, under the client's own model.</summary>
    [Test]
    public async Task StoppedBeforeItsOpening_ThePromptIsABoundToo()
    {
        var line = await LineStoppedAfterAsync("");

        Assert.Multiple(() =>
        {
            Assert.That(line.Most?.Input ?? 0, Is.Positive);
            Assert.That((line.Most?.CacheRead, line.Most?.Output), Is.EqualTo(((long?)null, (long?)900)));
            Assert.That(line.Model, Is.EqualTo("claude-haiku-5-5"));
        });
    }

    /// <summary>
    /// A connection that gives what the API has sent and then waits, as a model that is thinking does; the person
    /// stops the turn as the wait begins.
    /// </summary>
    private sealed class StalledStream(byte[] sent, CancellationTokenSource stop) : MemoryStream(sent)
    {
        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            int read = await base.ReadAsync(buffer, cancellationToken);
            if (read > 0) return read;

            // Not awaited: the stop reaches this same read through its token.
            _ = stop.CancelAsync();
            await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken);
            return 0;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }
}
