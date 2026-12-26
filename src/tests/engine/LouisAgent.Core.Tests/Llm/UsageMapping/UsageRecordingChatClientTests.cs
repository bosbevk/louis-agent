using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Llm.UsageMapping;

/// <summary>One record per request, streaming or not, and no message text in any.</summary>
public class UsageRecordingChatClientTests
{
    private static ChatResponse Reply(string text, UsageDetails? usage = null) =>
        new(new ChatMessage(ChatRole.Assistant, text))
        {
            Usage = usage,
            ModelId = "claude-haiku-4-5-20251001",
            FinishReason = ChatFinishReason.Stop,
        };

    [Test]
    public async Task GetResponse_WritesOneRecordWithCountsAndScope()
    {
        var sink = new ListUsageSink();
        var usage = new UsageDetails
        {
            InputTokenCount = 10_266,
            CachedInputTokenCount = 10_227,
            OutputTokenCount = 206
        };
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("Hello.", usage)), sink);

        using (UsageScope.Begin(UsagePurpose.Summary))
            await client.GetResponseAsync("Say hello.");

        Assert.That(sink.Records, Has.Count.EqualTo(1));
        UsageRecord record = sink.Records[0];
        Assert.That(record.Tokens, Is.EqualTo(new UsageTokens(39, null, 10_227, 206, null)));
        Assert.That(record.Round, Is.EqualTo(1));
        Assert.That(record.Purpose, Is.EqualTo(UsagePurpose.Summary));
        Assert.That(record.Model, Is.EqualTo("claude-haiku-4-5-20251001"));
        Assert.That(record.Stop, Is.EqualTo("stop"));
    }

    [Test]
    public async Task ASubSessionsRequests_CarryTheParentTurn_AndTheParentsOwnRecordsAreThatTurn()
    {
        // A parent turn with one child writes both records, and both name the parent turn, so they add up.
        var sink = new ListUsageSink();
        using var client =
            new UsageRecordingChatClient(new FakeChatClient(_ => Reply("parent"), _ => Reply("child")), sink);

        using (UsageScope.Begin(host: "api", session: "sess_parent", turn: 4))
            await client.GetResponseAsync("delegate this");
        using (UsageScope.Begin(host: "api", session: "sess_child", turn: 1,
                   tags: new UsageTags("sub-session:coder", null, null, "sess_parent#4")))
            await client.GetResponseAsync("the task");

        var (parent, child) = (sink.Records[0], sink.Records[1]);
        Assert.That($"{parent.Session}#{parent.Turn}", Is.EqualTo("sess_parent#4"));
        Assert.That(child.Parent, Is.EqualTo("sess_parent#4"));
        Assert.That(JsonSerializer.Serialize(child, JsonlUsageSink.Json), Does.Contain("\"parent\":\"sess_parent#4\""),
            "the ledger's field");
    }

    [Test]
    public async Task GetResponse_TwoRequestsInOneScope_AreRounds1And2()
    {
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("one"), _ => Reply("two")), sink);

        using (UsageScope.Begin())
        {
            await client.GetResponseAsync("first");
            await client.GetResponseAsync("second");
        }

        Assert.That(sink.Records.Select(r => r.Round), Is.EqualTo(new[] { 1, 2 }));
    }

    [Test]
    public async Task GetResponse_NoScope_RecordsRound1AsTurn()
    {
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("hi")), sink);

        await client.GetResponseAsync("hi");

        Assert.That(sink.Records.Single().Round, Is.EqualTo(1));
        Assert.That(sink.Records.Single().Purpose, Is.EqualTo(UsagePurpose.Turn));
    }

    [Test]
    public async Task GetResponse_NoUsageReported_CountsNullNotZero()
    {
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("hi", usage: null)), sink);

        await client.GetResponseAsync("hi");

        Assert.That(sink.Records.Single().Tokens, Is.EqualTo(new UsageTokens(null, null, null, null, null)));
    }

    [Test]
    public async Task GetResponse_ResponseWithoutModel_UsesDefaultModel()
    {
        var sink = new ListUsageSink();
        var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, "hi"));
        using var client =
            new UsageRecordingChatClient(new FakeChatClient(_ => response), sink, defaultModel: "qwen2.5-coder");

        await client.GetResponseAsync("hi");

        Assert.That(sink.Records.Single().Model, Is.EqualTo("qwen2.5-coder"));
    }

    [Test]
    public async Task GetStreamingResponse_UsageInLastUpdate_WritesOneRecordWhenStreamEnds()
    {
        // FakeChatClient streams each content as an update and ends with the finish reason, so the UsageContent arrives
        // near the end, as Anthropic's does.
        var sink = new ListUsageSink();
        var usage = new UsageDetails
        {
            InputTokenCount = 10_266,
            CachedInputTokenCount = 10_227,
            OutputTokenCount = 137
        };
        var response =
            new ChatResponse(new ChatMessage(ChatRole.Assistant, [new TextContent("Hello!"), new UsageContent(usage)]));
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => response), sink,
            defaultModel: "claude-haiku-4-5-20251001");

        int recordsWhileStreaming = 0;
        await foreach (var _ in client.GetStreamingResponseAsync("Say hello."))
            recordsWhileStreaming = Math.Max(recordsWhileStreaming, sink.Records.Count);

        Assert.That(recordsWhileStreaming, Is.Zero);
        UsageRecord record = sink.Records.Single();
        Assert.That(record.Tokens, Is.EqualTo(new UsageTokens(39, null, 10_227, 137, null)));
        Assert.That(record.Stop, Is.EqualTo("stop"));
        Assert.That(record.Model, Is.EqualTo("claude-haiku-4-5-20251001"));
    }

    [Test]
    public async Task GetStreamingResponse_PassesEveryUpdateThroughUnchanged()
    {
        var response =
            new ChatResponse(new ChatMessage(ChatRole.Assistant, [new TextContent("a"), new TextContent("b")]));
        var inner = new FakeChatClient(_ => response, _ => response);
        using var client = new UsageRecordingChatClient(inner, new ListUsageSink());

        var direct = await inner.GetStreamingResponseAsync("x").ToListAsync();
        var recorded = await client.GetStreamingResponseAsync("x").ToListAsync();

        Assert.That(recorded.Select(u => u.Text), Is.EqualTo(direct.Select(u => u.Text)));
        Assert.That(recorded.Select(u => u.FinishReason), Is.EqualTo(direct.Select(u => u.FinishReason)));
    }

    [Test]
    public async Task GetStreamingResponse_TwoRequestsInOneScope_AreRounds1And2()
    {
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("one"), _ => Reply("two")), sink);

        using (UsageScope.Begin())
        {
            await client.GetStreamingResponseAsync("first").ToListAsync();
            await client.GetStreamingResponseAsync("second").ToListAsync();
        }

        Assert.That(sink.Records.Select(r => r.Round), Is.EqualTo(new[] { 1, 2 }));
    }

    [Test]
    public async Task GetStreamingResponse_CallerStopsEarly_RecordsWhatWasReportedAsCancelled()
    {
        // A host that stops reading (the user pressed stop) disposes the stream before the provider finishes it.
        var sink = new ListUsageSink();
        var usage = new UsageDetails
        {
            InputTokenCount = 500,
            OutputTokenCount = 20
        };
        var response =
            new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new UsageContent(usage), new TextContent("partial")]));
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => response), sink);

        await foreach (var update in client.GetStreamingResponseAsync("hi"))
            if (update.Contents.OfType<UsageContent>().Any())
                break;

        UsageRecord record = sink.Records.Single();
        Assert.That(record.Stop, Is.EqualTo(UsageRecordingChatClient.Cancelled));
        Assert.That(record.Tokens.Input, Is.EqualTo(500));
    }

    [Test]
    public void GetStreamingResponse_TokenCancelled_RecordsCancelled()
    {
        var sink = new ListUsageSink();
        using var client =
            new UsageRecordingChatClient(new FailingStreamClient(new OperationCanceledException()), sink);

        Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await client.GetStreamingResponseAsync("hi").ToListAsync());

        Assert.That(sink.Records.Single().Stop, Is.EqualTo(UsageRecordingChatClient.Cancelled));
    }

    /// <summary>
    /// A provider that refuses before any words is passed on and leaves no record, as a failed call that isn't
    /// streamed does.
    /// </summary>
    [Test]
    public void GetStreamingResponse_RefusedBeforeAnyWords_NotRecorded()
    {
        var sink = new ListUsageSink();
        var refused = new FailingStreamClient(new HttpRequestException("529 overloaded"), speaksFirst: false);
        using var client = new UsageRecordingChatClient(refused, sink);

        Assert.ThrowsAsync<HttpRequestException>(async () =>
            await client.GetStreamingResponseAsync("hi").ToListAsync());

        Assert.That(sink.Records, Is.Empty);
    }

    [Test]
    public void GetResponse_Cancelled_RecordsCancelledWithUnknownTokensAndRethrows()
    {
        // The orchestrator's triage doesn't stream; a timed-out call (TaskCanceledException from the HttpClient)
        // must still reach the ledger, as a cancelled stream does. Its tokens are unknown (null), never 0.
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(
            new FailingStreamClient(new TaskCanceledException("HttpClient.Timeout of 100 seconds elapsed")), sink,
            defaultModel: "llama3.1");

        using (UsageScope.Begin(host: "orchestrator", session: "sess_1", turn: 1))
            Assert.ThrowsAsync<TaskCanceledException>(async () => await client.GetResponseAsync("triage this"));

        UsageRecord record = sink.Records.Single();
        Assert.That(record.Stop, Is.EqualTo(UsageRecordingChatClient.Cancelled));
        Assert.That(record.Tokens, Is.EqualTo(new UsageTokens(null, null, null, null, null)));
        Assert.That((record.Host, record.Session, record.Model), Is.EqualTo(("orchestrator", "sess_1", "llama3.1")));
    }

    [Test]
    public void GetResponse_ProviderError_NotRecorded()
    {
        // A call that isn't streamed gives nothing before it fails, so there is nothing the ledger can count.
        var sink = new ListUsageSink();
        using var client =
            new UsageRecordingChatClient(new FailingStreamClient(new HttpRequestException("529 overloaded")), sink);

        Assert.ThrowsAsync<HttpRequestException>(async () => await client.GetResponseAsync("hi"));

        Assert.That(sink.Records, Is.Empty);
    }

    [Test]
    public async Task GetResponse_RecordCarriesTheScopesHostSessionAndTurn()
    {
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("hi")), sink);

        using (UsageScope.Begin(host: "acp", session: "sess_7", turn: 2))
            await client.GetResponseAsync("hi");

        UsageRecord record = sink.Records.Single();
        Assert.That((record.Host, record.Session, record.Turn), Is.EqualTo(("acp", "sess_7", (int?)2)));
    }

    [Test]
    public async Task GetResponse_RecordCarriesTheScopesTags()
    {
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("hi")), sink);

        using (UsageScope.Begin(host: "api",
                   tags: new UsageTags("fix:e8b0b572223d", "run-20261010-160000", "order-service")))
            await client.GetResponseAsync("hi");

        UsageRecord record = sink.Records.Single();
        Assert.That((record.Task, record.Run, record.Service),
            Is.EqualTo(("fix:e8b0b572223d", "run-20261010-160000", "order-service")));
    }

    /// <summary>A visitor's request carries their day's tag from the scope.</summary>
    [Test]
    public async Task GetResponse_RecordCarriesTheScopesVisitor()
    {
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("hi")), sink);

        using (UsageScope.Begin(host: "api", tags: new UsageTags(null, null, "open-door", Visitor: "3f9c0a1b")))
            await client.GetResponseAsync("hi");

        Assert.That(sink.Records.Single().Visitor, Is.EqualTo("3f9c0a1b"));
    }

    /// <summary>A request carries the cause of the turn it ran in, so its row says why the turn ran.</summary>
    [Test]
    public async Task GetResponse_RecordCarriesTheScopesCause()
    {
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("hi")), sink);

        using (UsageScope.Begin(host: "api", session: "s-9", tags: new UsageTags(null, null, null, Cause: "nightly")))
            await client.GetResponseAsync("hi");

        Assert.That(sink.Records.Single().Cause, Is.EqualTo("nightly"));
    }

    /// <summary>A turn with no cause leaves the row's cause empty, and never fills it with the session's id.</summary>
    [Test]
    public async Task GetResponse_ATurnWithNoCause_HasNoneAndNeverTheSessionId()
    {
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("hi")), sink);

        using (UsageScope.Begin(host: "api", session: "s-9"))
            await client.GetResponseAsync("hi");

        Assert.That(sink.Records.Single().Cause, Is.Null);
    }

    [Test]
    public async Task GetStreamingResponse_DisposedOutsideTheScope_KeepsTheScopeItStartedIn()
    {
        // A host may dispose the stream after its scope is gone (the API's await using); the record still says whose
        // it was.
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("partial")), sink);
        var usage = UsageScope.Begin(host: "api", session: "sess_9", turn: 1);
        usage.Dispose();

        var stream = client.GetStreamingResponseAsync("hi").GetAsyncEnumerator();
        using (usage.Activate()) await stream.MoveNextAsync();
        await stream.DisposeAsync();

        UsageRecord record = sink.Records.Single();
        Assert.That((record.Host, record.Session, record.Stop),
            Is.EqualTo(("api", "sess_9", UsageRecordingChatClient.Cancelled)));
    }

    [Test]
    public async Task Record_ContainsNoMessageText()
    {
        const string marker = "SECRET-PROMPT-MARKER-7f3a";
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply($"echo {marker}")), sink);

        await client.GetResponseAsync($"Repeat {marker}");

        Assert.That(JsonSerializer.Serialize(sink.Records.Single()), Does.Not.Contain(marker));
    }

    private static List<ChatMessage> Prompted(params ChatMessage[] after) =>
        [new(ChatRole.System, "Jy is Puls."), new(ChatRole.User, "hi"), .. after];

    private static readonly ChatOptions Tooled = new()
    {
        Tools =
        [
            AIFunctionFactory.CreateDeclaration("GetToday", "Today's date.",
                JsonDocument.Parse("""{"type":"object","properties":{}}""").RootElement)
        ],
    };

    [Test]
    public async Task GetResponse_RecordsThePromptHashOfWhatItWasSent()
    {
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("hi")), sink);

        await client.GetResponseAsync(Prompted(), Tooled);

        Assert.That(sink.Records.Single().PromptHash, Is.EqualTo(PromptHash.Of(Prompted(), Tooled)));
    }

    [Test]
    public async Task GetStreamingResponse_RecordsThePromptHashOfWhatItWasSent()
    {
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("hi")), sink);

        await client.GetStreamingResponseAsync(Prompted(), Tooled).ToListAsync();

        Assert.That(sink.Records.Single().PromptHash, Is.EqualTo(PromptHash.Of(Prompted(), Tooled)));
    }

    [Test]
    public async Task TwoRoundsOfOneTurn_RecordTheSameHash()
    {
        // The second round adds the first's reply and a tool result after the same prompt and tools.
        var sink = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => Reply("one"), _ => Reply("two")), sink);

        using (UsageScope.Begin())
        {
            await client.GetResponseAsync(Prompted(), Tooled);
            await client.GetResponseAsync(Prompted(
                new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("c1", "GetToday")]),
                new ChatMessage(ChatRole.Tool, [new FunctionResultContent("c1", "2026-10-25")])), Tooled);
        }

        Assert.That(sink.Records[0].PromptHash, Is.Not.Null);
        Assert.That(sink.Records[1].PromptHash, Is.EqualTo(sink.Records[0].PromptHash));
    }

    [Test]
    public void ACancelledRequest_RecordsItsHashToo()
    {
        var sink = new ListUsageSink();
        using var client =
            new UsageRecordingChatClient(new FailingStreamClient(new TaskCanceledException("timeout")), sink);

        Assert.ThrowsAsync<TaskCanceledException>(async () => await client.GetResponseAsync(Prompted(), Tooled));

        Assert.That(sink.Records.Single().PromptHash, Is.EqualTo(PromptHash.Of(Prompted(), Tooled)));
    }
}
