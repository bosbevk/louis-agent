using System.Text.Json;
using LouisAgent.Core.Llm.UsageMapping;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Llm.UsageMapping;

/// <summary>
/// The line a request leaves when it ends before its usage came: its tokens and its cost stay unknown, and beside them
/// stands the most it can have used.
/// </summary>
public class EndedEarlyRequestTests
{
    /// <summary>A model the price table knows, asked for by name, and the longest reply it may give.</summary>
    private static readonly ChatOptions Asked = new()
    {
        ModelId = "claude-haiku-5-5",
        MaxOutputTokens = 900,
    };

    /// <summary>Nothing is known of what was used.</summary>
    private static readonly UsageTokens Unknown = new(null, null, null, null, null);

    /// <summary>A price for the model asked for, so an unknown cost is never for want of one.</summary>
    private static readonly PriceTable Prices = new()
    {
        Models = new Dictionary<string, ModelPrice>
        {
            ["claude-haiku-5-5"] = new()
            {
                Input = 1,
                Output = 1,
                CacheRead = 1,
                CacheWrite5m = 1,
                CacheWrite1h = 1,
            },
        },
    };

    /// <summary>Streams a request to its end or its failure, and hands back the lines it left, priced.</summary>
    private static async Task<List<UsageRecord>> LinesOfAsync(IChatClient model)
    {
        var ledger = new ListUsageSink();
        using var client = new UsageRecordingChatClient(model, new PricingUsageSink(ledger, Prices));
        try
        {
            await client.GetStreamingResponseAsync("hi", Asked).ToListAsync();
        }
        catch (Exception)
        {
            // How it ended is the line's to say.
        }

        return ledger.Records;
    }

    /// <summary>A stopped answer's line says the most it can have used, and never a count or a cost.</summary>
    [Test]
    public async Task AStoppedAnswer_KeepsItsCostUnknown_BesideTheMostItCanHaveUsed()
    {
        var line = (await LinesOfAsync(new FailingStreamClient(new OperationCanceledException()))).Single();

        Assert.Multiple(() =>
        {
            Assert.That(line.Stop, Is.EqualTo("cancelled"));
            Assert.That(line.Tokens, Is.EqualTo(Unknown));
            Assert.That(line.Cost, Is.Null, "a bound is never a cost");
            Assert.That(line.Most?.Output, Is.EqualTo(900), "the longest reply it was allowed");
            Assert.That(line.Most?.Input ?? 0, Is.Positive);
        });
    }

    /// <summary>
    /// Stopped before the reply named its model, the line has the one that was asked for, so it can be priced.
    /// </summary>
    [Test]
    public async Task AStoppedAnswer_IsFiledUnderTheModelItAsked()
    {
        var line = (await LinesOfAsync(new FailingStreamClient(new OperationCanceledException()))).Single();

        Assert.That(line.Model, Is.EqualTo("claude-haiku-5-5"));
    }

    /// <summary>With no model on the request, the line has the one the client asks by default.</summary>
    [Test]
    public void ARequestThatNamesNoModel_IsFiledUnderTheClientsOwn()
    {
        var ledger = new ListUsageSink();
        var stopped = new FailingStreamClient(new OperationCanceledException());
        using var client = new UsageRecordingChatClient(new NamedModel(stopped, "claude-haiku-5-5"), ledger);

        Assert.ThrowsAsync<OperationCanceledException>(async () => await client.GetResponseAsync("hi"));

        Assert.That(ledger.Records.Single().Model, Is.EqualTo("claude-haiku-5-5"));
    }

    /// <summary>A request that isn't streamed and times out leaves the same line.</summary>
    [Test]
    public void ATimedOutRequest_SaysTheMostItCanHaveUsedToo()
    {
        var ledger = new ListUsageSink();
        var timedOut = new FailingStreamClient(new TaskCanceledException("HttpClient.Timeout elapsed"));
        using var client = new UsageRecordingChatClient(timedOut, ledger);

        Assert.ThrowsAsync<TaskCanceledException>(async () => await client.GetResponseAsync("hi", Asked));

        var line = ledger.Records.Single();
        Assert.Multiple(() =>
        {
            Assert.That(line.Tokens, Is.EqualTo(Unknown));
            Assert.That(line.Most?.Output, Is.EqualTo(900));
        });
    }

    /// <summary>An answer that broke off after its first words has a line, since the words were made.</summary>
    [Test]
    public async Task AnAnswerThatBrokeOff_LeavesALine_WithNoCountAndNoCost()
    {
        var lines = await LinesOfAsync(new FailingStreamClient(new HttpRequestException("the connection broke")));

        Assert.That(lines, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(lines[0].Stop, Is.EqualTo("failed"));
            Assert.That(lines[0].Tokens, Is.EqualTo(Unknown));
            Assert.That(lines[0].Cost, Is.Null);
            Assert.That(lines[0].Most?.Output, Is.EqualTo(900));
        });
    }

    /// <summary>How an answer ends early, streamed and not: the failure that must reach the caller unchanged.</summary>
    private static readonly TestCaseData[] EarlyEnds =
    [
        new TestCaseData(new OperationCanceledException(), true).SetArgDisplayNames("a stopped stream"),
        new TestCaseData(new HttpRequestException("the connection broke"), true).SetArgDisplayNames("a broken stream"),
        new TestCaseData(new TaskCanceledException("timed out"), false).SetArgDisplayNames("a call that timed out"),
    ];

    /// <summary>
    /// When the prompt holds something that can't be written as JSON, the caller still gets the real stop or failure,
    /// and the line is kept with its bound.
    /// </summary>
    [TestCaseSource(nameof(EarlyEnds))]
    public async Task APromptThatCantBeWritten_HidesNoFailure_AndLosesNoLine(Exception ended, bool streamed)
    {
        var halfAPair = JsonDocument.Parse("\"\\ud83d\"").RootElement;
        ChatMessage[] messages =
        [
            new(ChatRole.User, new string('w', 2_000)),
            new(ChatRole.Tool, [new FunctionResultContent("c1", halfAPair)]),
        ];
        var ledger = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FailingStreamClient(ended), ledger);

        Exception? reached = null;
        try
        {
            if (streamed) await client.GetStreamingResponseAsync(messages, Asked).ToListAsync();
            else await client.GetResponseAsync(messages, Asked);
        }
        catch (Exception ex)
        {
            reached = ex;
        }

        Assert.Multiple(() =>
        {
            Assert.That(reached, Is.SameAs(ended));
            Assert.That(ledger.Records.Select(line => line.Most?.Input >= 2_000), Is.EqualTo(new[] { true }));
        });
    }

    /// <summary>A provider that refuses before any words, its stream open or not, leaves no line.</summary>
    [Test]
    public async Task ARefusalBeforeAnyWords_LeavesNoLine()
    {
        var refused = new FailingStreamClient(new HttpRequestException("529 overloaded"), speaksFirst: false);

        Assert.That(await LinesOfAsync(refused), Is.Empty);
    }

    /// <summary>
    /// A turn stopped before its next request leaves that request's line with no bound: it was never sent, so it can't
    /// have used anything.
    /// </summary>
    [TestCase(true, TestName = "AStreamStoppedBeforeItWasSent_HasNoBound")]
    [TestCase(false, TestName = "ACallStoppedBeforeItWasSent_HasNoBound")]
    public void StoppedBeforeItWasSent(bool streamed)
    {
        var ledger = new ListUsageSink();
        var model = new FailingStreamClient(new OperationCanceledException(), speaksFirst: false);
        using var client = new UsageRecordingChatClient(model, ledger);
        var stopped = new CancellationToken(canceled: true);

        Assert.CatchAsync<OperationCanceledException>(async () =>
        {
            if (streamed) await client.GetStreamingResponseAsync("hi", Asked, stopped).ToListAsync();
            else await client.GetResponseAsync("hi", Asked, stopped);
        });

        var line = ledger.Records.Single();
        Assert.Multiple(() =>
        {
            Assert.That(line.Stop, Is.EqualTo("cancelled"));
            Assert.That(line.Most, Is.Null);
            Assert.That(line.Model, Is.EqualTo("claude-haiku-5-5"), "the model it would have asked");
        });
    }

    /// <summary>An answer that finished, or was stopped after its usage came, has its counts and no bound.</summary>
    [Test]
    public async Task ARequestWhoseUsageCame_HasNoBound()
    {
        var usage = new UsageDetails
        {
            InputTokenCount = 500,
            OutputTokenCount = 20,
        };
        AIContent[] contents = [new UsageContent(usage), new TextContent("Hello.")];
        var reply = new ChatResponse(new ChatMessage(ChatRole.Assistant, contents));
        var ledger = new ListUsageSink();
        using var client = new UsageRecordingChatClient(new FakeChatClient(_ => reply, _ => reply), ledger);

        await client.GetStreamingResponseAsync("hi", Asked).ToListAsync();
        await foreach (var _ in client.GetStreamingResponseAsync("hi", Asked)) break;

        Assert.Multiple(() =>
        {
            Assert.That(ledger.Records.Select(line => line.Stop), Is.EqualTo(new[] { "stop", "cancelled" }));
            Assert.That(ledger.Records.Select(line => line.Tokens.Input), Is.All.EqualTo(500));
            Assert.That(ledger.Records.Select(line => line.Most), Is.All.Null);
        });
    }

    /// <summary>The bound is written to the ledger and read back; a line without one doesn't mention it.</summary>
    [Test]
    public async Task TheLedger_KeepsTheBound_AndOnlyWhereThereIsOne()
    {
        var line = (await LinesOfAsync(new FailingStreamClient(new OperationCanceledException()))).Single();

        string written = JsonSerializer.Serialize(line, JsonlUsageSink.Json);
        string without = JsonSerializer.Serialize(line with { Most = null }, JsonlUsageSink.Json);

        Assert.Multiple(() =>
        {
            Assert.That(written, Does.Contain("\"most\":{").And.Contain("\"cost\":null"));
            Assert.That(JsonSerializer.Deserialize<UsageRecord>(written, JsonlUsageSink.Json), Is.EqualTo(line));
            Assert.That(without, Does.Not.Contain("most"));
        });
    }

    /// <summary>A client that says which model it asks when a request names none, as a provider's does.</summary>
    private sealed class NamedModel(IChatClient inner, string model) : DelegatingChatClient(inner)
    {
        public override object? GetService(Type serviceType, object? serviceKey = null) =>
            serviceType == typeof(ChatClientMetadata)
                ? new ChatClientMetadata(defaultModelId: model)
                : base.GetService(serviceType, serviceKey);
    }
}
