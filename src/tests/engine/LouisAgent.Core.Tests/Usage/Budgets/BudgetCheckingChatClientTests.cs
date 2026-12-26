using LouisAgent.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Usage.Budgets;

/// <summary>
/// The check before each model request: a budget at its limit sends nothing to the model and ends the
/// turn; a warning lets the request go and is kept on the turn's scope; with no check every request goes; and inside
/// a tool loop each round is checked, not only the first.
/// </summary>
public class BudgetCheckingChatClientTests
{
    /// <summary>A chat's cap of ten cents, passed.</summary>
    private static readonly BudgetReached ChatCap = new("chat-cap", 0.103m, 0.10m, null);

    /// <summary>The same cap at eighty percent, a warning the visitor sees.</summary>
    private static readonly BudgetWarning EightyPercent = new("chat-cap", 0.8m, 0.084m, 0.10m, ToTheVisitor: true);

    /// <summary>The model saying this.</summary>
    private static ChatResponse Say(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    /// <summary>A person saying hello.</summary>
    private static ChatMessage[] Hello => [new(ChatRole.User, "hello")];

    /// <summary>A check that answers each request, numbered from 1, with the verdict given, and counts them.</summary>
    private sealed class ScriptedCheck(Func<int, BudgetVerdict> verdictFor) : IBudgetCheck
    {
        /// <summary>How many requests it was asked about.</summary>
        public int Asked { get; private set; }

        /// <summary>The verdict for this request's number.</summary>
        public ValueTask<BudgetVerdict> BeforeAsync(UsageScope scope, CancellationToken cancellationToken) =>
            ValueTask.FromResult(verdictFor(++Asked));
    }

    /// <summary>At a budget's limit nothing reaches the model, and the turn ends with the budget reached.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public void AtTheLimit_NothingIsSent_AndTheTurnEnds(bool streamed)
    {
        var model = new FakeChatClient(_ => Say("never"));
        var client = new BudgetCheckingChatClient(model);
        using var turn = UsageScope.Begin(check: new ScriptedCheck(_ => new BudgetVerdict(ChatCap, [])));

        var stopped = Assert.ThrowsAsync<BudgetReachedException>(() => AskAsync(client, streamed));

        Assert.Multiple(() =>
        {
            Assert.That(stopped!.Reached, Is.EqualTo(ChatCap));
            Assert.That(model.Requests, Is.Empty, "the model was never asked");
        });
    }

    /// <summary>
    /// The stop says the limit and what is known to be spent apart, since a budget can be at its limit with less than
    /// that spent.
    /// </summary>
    [Test]
    public void TheStop_SaysTheLimit_AndTheKnownCostApart()
    {
        var stopped = new BudgetReachedException(new BudgetReached("chat-cap", 0.02m, 0.10m, null));

        Assert.That(stopped.Message, Is.EqualTo("""
            Budget chat-cap has reached its limit of $0.10, so no request was sent. $0.02 is known to be spent, and an answer that was stopped or failed counts at the most it could cost
            """));
    }

    /// <summary>A warning lets the request go, and waits on the turn's scope to be sent.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AWarning_LetsTheRequestGo_AndIsKeptOnTheTurn(bool streamed)
    {
        var model = new FakeChatClient(_ => Say("hi"));
        var client = new BudgetCheckingChatClient(model);
        using var turn = UsageScope.Begin(check: new ScriptedCheck(_ => new BudgetVerdict(null, [EightyPercent])));

        await AskAsync(client, streamed);

        Assert.Multiple(() =>
        {
            Assert.That(model.Requests, Has.Count.EqualTo(1));
            Assert.That(turn.TakeWarnings(), Is.EqualTo(new[] { EightyPercent }));
        });
    }

    /// <summary>With no check on the turn, as in the CLI or Rider, every request goes as it did.</summary>
    [Test]
    public async Task WithNoCheck_EveryRequestGoes()
    {
        var model = new FakeChatClient(_ => Say("hi"));
        using var turn = UsageScope.Begin();

        await AskAsync(new BudgetCheckingChatClient(model), streamed: true);

        Assert.That(model.Requests, Has.Count.EqualTo(1));
    }

    /// <summary>
    /// Inside a tool loop each round is its own request, and each is checked: a budget reached after the first round
    /// stops the second before it is sent.
    /// </summary>
    [Test]
    public void InAToolLoop_EachRoundIsChecked()
    {
        var model = new FakeChatClient(_ => ReadAFile(), _ => Say("never"));
        var engine = AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), model,
                TestPaths.Agent(), new EngineLimits())
            .WithToolsets(TestPaths.Toolsets(TestPaths.Agent(), [TestToolset.Files.Wire()]))
            .WithAudit(InMemoryAuditSink.Shared).Build();
        var check = new ScriptedCheck(asked => asked == 1 ? BudgetVerdict.Go : new BudgetVerdict(ChatCap, []));
        using var turn = UsageScope.Begin(check: check);

        Assert.ThrowsAsync<BudgetReachedException>(async () =>
        {
            await foreach (var _ in engine.StreamPromptAsync(engine.StartConversation(), "read it"))
            {
            }
        });

        Assert.Multiple(() =>
        {
            Assert.That(check.Asked, Is.EqualTo(2), "the first round and the second");
            Assert.That(model.Requests, Has.Count.EqualTo(1), "the second round was never sent");
        });
    }

    /// <summary>The model asks to read a file, so the loop runs a tool and asks it again.</summary>
    private static ChatResponse ReadAFile() =>
        new(new ChatMessage(ChatRole.Assistant,
        [
            new FunctionCallContent("call-1", "ReadWorkspaceFile",
                new Dictionary<string, object?> { ["relativePath"] = "no-such-file.txt" })
        ]));

    /// <summary>One request, whole or streamed to its end.</summary>
    private static async Task AskAsync(IChatClient client, bool streamed)
    {
        if (!streamed)
        {
            await client.GetResponseAsync(Hello);
            return;
        }

        await foreach (var _ in client.GetStreamingResponseAsync(Hello))
        {
        }
    }
}
