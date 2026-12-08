using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Turns;

/// <summary>
/// A turn keeps to the limits its host set, not to fixed numbers: its rounds of tools, its answer's length, how often a
/// cut-off answer is carried on, and when a tool's result is summarised and from how much of it. Each is set away from
/// its default here, so a fixed number would fail.
/// </summary>
public class TurnLimitsTests
{
    /// <summary>The length of the result <see cref="BigTools"/> hands back.</summary>
    private const int ResultLength = 150;

    /// <summary>An engine on the model given, keeping to the turn limits given, with <see cref="BigTools"/>.</summary>
    private static AgentEngine Engine(IChatClient client, TurnLimits turns) =>
        AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), client, TestPaths.Agent(),
                new EngineLimits { Turns = turns })
            .WithToolsets([new BigTools()])
            .WithAudit(InMemoryAuditSink.Shared).Build();

    /// <summary>A model that asks for a tool on every request, so a turn always runs into its rounds.</summary>
    private static FakeChatClient NeverStopsCallingTools() => new(Enumerable.Range(1, 15)
        .Select<int, Func<IList<ChatMessage>, ChatResponse>>(i => _ => new ChatResponse(new ChatMessage(
            ChatRole.Assistant, [new FunctionCallContent($"call_{i}", "GetToday", new Dictionary<string, object?>())])))
        .ToArray());

    /// <summary>A turn runs as many rounds of tools as its limit, then one last request to answer.</summary>
    [Test]
    public async Task ARoundsLimit_IsTheTurns()
    {
        var client = NeverStopsCallingTools();
        var engine = Engine(client, new TurnLimits { ToolRounds = 2 });

        await engine.ProcessPromptAsync(engine.StartConversation(), "go");

        Assert.That(client.Requests, Has.Count.EqualTo(3));
    }

    /// <summary>Each request asks for no longer an answer than the limit.</summary>
    [Test]
    public async Task AnAnswersLength_IsTheLimit()
    {
        var client = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "hi")));
        var engine = Engine(client, new TurnLimits { OutputTokens = 1_234 });

        await engine.ProcessPromptAsync(engine.StartConversation(), "hello");

        Assert.That(client.Requests[0].Options!.MaxOutputTokens, Is.EqualTo(1_234));
    }

    /// <summary>A cut-off answer is carried on only as often as the limit says.</summary>
    [Test]
    public async Task ACutOffAnswer_IsCarriedOnAsOftenAsTheLimit()
    {
        var client = new FakeChatClient(Enumerable.Range(1, 4)
            .Select<int, Func<IList<ChatMessage>, ChatResponse>>(i => _ =>
                new ChatResponse(new ChatMessage(ChatRole.Assistant, $"part {i}"))
                {
                    FinishReason = ChatFinishReason.Length
                })
            .ToArray());
        var engine = Engine(client, new TurnLimits { CutOffContinuations = 1 });

        await foreach (var _ in engine.StreamPromptAsync(engine.StartConversation(), "write a lot"))
        {
        }

        Assert.That(client.Requests, Has.Count.EqualTo(2));
    }

    /// <summary>
    /// A result longer than the limit is summarised, from no more of it than the summary's limit.
    /// </summary>
    [Test]
    public async Task AResultPastTheLimit_IsSummarised_FromNoMoreThanTheSummarysLimit()
    {
        var client = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new FunctionCallContent("call_1", "Big", new Dictionary<string, object?>())])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "a lot of x")),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "done")));
        var turns = new TurnLimits
        {
            ToolResultCharacters = 100,
            SummaryInputCharacters = 120
        };
        var engine = Engine(client, turns);

        await engine.ProcessPromptAsync(engine.StartConversation(), "how big is it?");

        string summaryRequest = client.Requests[1].Messages.Last().Text;
        Assert.That(client.Requests[1].Options!.Tools, Is.Null, "the second request is the summary");
        Assert.That(summaryRequest, Does.Contain(new string('x', 120)).And.Not.Contain(new string('x', 121)));
    }

    /// <summary>A tool whose one result is longer than the tests' limit and shorter than the default.</summary>
    private sealed class BigTools
    {
        /// <summary>A result of 150 characters.</summary>
        [System.ComponentModel.Description("A long result.")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string Big() => new('x', ResultLength);
    }
}
