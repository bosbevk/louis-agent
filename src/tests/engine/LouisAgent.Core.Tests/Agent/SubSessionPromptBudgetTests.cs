using LouisAgent.Choices;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Tests.Config.Settings;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent;

/// <summary>
/// A subagent working for another session has to answer before its prompt gets too big: once the next request would
/// pass the budget, it keeps its tools but may not call them, so it answers with what it found.
/// </summary>
public class SubSessionPromptBudgetTests
{
    /// <summary>
    /// An engine with the files toolset, the given prompt budget, and a sink that catches its usage.
    /// </summary>
    private static AgentEngine Engine(IChatClient client, IUsageSink sink, int budget)
    {
        // A sub-session's subagent that reads many files can grow its prompt past the long-prompt price.
        AgentOptions options = TestPaths.Agent();
        var limits = new EngineLimits { Delegation = new DelegationLimits { SubSessionPromptBudget = budget } };
        return AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills), client, options, limits)
            .WithToolsets(TestPaths.Toolsets(options, [TestToolset.Files.Wire()]))
            .WithUsage(sink)
            .WithAudit(InMemoryAuditSink.Shared).Build();
    }

    /// <summary>Rounds 1–4 call a tool, each prompt 300 tokens bigger than the last; round 5 answers.</summary>
    private static FakeChatClient GrowingPrompt() => new(Enumerable.Range(1, 4)
        .Select<int, Func<IList<ChatMessage>, ChatResponse>>(i => _ => new ChatResponse(new ChatMessage(
            ChatRole.Assistant,
            [
                new FunctionCallContent($"call_{i}", "GetToday", new Dictionary<string, object?>()),
                new UsageContent(new UsageDetails
                {
                    InputTokenCount = 300 * i,
                    OutputTokenCount = 10
                }),
            ])))
        .Append(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "The answer, from what I found.")))
        .ToArray());

    /// <summary>
    /// Runs one turn with the growing prompt as a session under the given parent, and hands back the client so a
    /// test can look at every request it got.
    /// </summary>
    private static async Task<FakeChatClient> RunAsync(int budget, string? parent, Action<UsageScope>? before = null)
    {
        var client = GrowingPrompt();
        var engine = Engine(client, new ListUsageSink(), budget);
        using (var scope =
               UsageScope.Begin(session: "sess_child", turn: 1, tags: new UsageTags(null, null, null, parent)))
        {
            before?.Invoke(scope);
            await foreach (var _ in engine.StreamPromptAsync(engine.StartConversation(), "count them"))
            {
            }
        }

        return client;
    }

    /// <summary>
    /// What a finished subagent spent doesn't count against this prompt's size; only the real prompts do.
    /// </summary>
    [Test]
    public async Task ARollUpInTheScope_DoesNotCountTowardTheBudget()
    {
        // A sub-session's roll-up record carries the subagent's tokens, not this prompt's size.
        // Counted, its 5,000 input tokens would already be over the budget before the first request.
        var client = await RunAsync(budget: 1_000, parent: "sess_puls#1", before: scope => scope.Add(new UsageRecord(
            DateTimeOffset.UtcNow, 0, UsagePurpose.SubSession, "api", "sess_child", 1, null, null, null,
            "sub-session:puls",
            new UsageTokens(5_000, 0, 0, 100, null), 1, "sub_session", Requests: 3)));

        Assert.That(client.Requests[0].Options?.ToolMode, Is.Not.EqualTo(ChatToolMode.None),
            "the first request keeps its tools");
        Assert.That(client.Requests[3].Options?.ToolMode, Is.EqualTo(ChatToolMode.None),
            "the budget still works on the real prompts");
    }

    /// <summary>
    /// A tool's reading of a file doesn't count against this prompt's size either: like a summary, it runs outside the
    /// loop, on its own prompt.
    /// </summary>
    [Test]
    public async Task AToolsRequestInTheScope_DoesNotCountTowardTheBudget()
    {
        // Counted, a reading's 5,000 input tokens would already be over the budget before the first request.
        var client = await RunAsync(budget: 1_000, parent: "sess_puls#1", before: scope => scope.Add(new UsageRecord(
            DateTimeOffset.UtcNow, 0, UsagePurpose.Tool, "api", "sess_child", 1, null, null, null, "claude-haiku-5-5",
            new UsageTokens(5_000, 0, 0, 100, null), 1, "end_turn")));

        Assert.That(client.Requests[0].Options?.ToolMode, Is.Not.EqualTo(ChatToolMode.None),
            "the first request keeps its tools");
        Assert.That(client.Requests[3].Options?.ToolMode, Is.EqualTo(ChatToolMode.None),
            "the budget still works on the real prompts");
    }

    /// <summary>
    /// Once the next prompt would go over the budget, the subagent has to answer, with its tool list left as it was.
    /// </summary>
    [Test]
    public async Task ASubSession_AnswersWithoutTools_OnceTheNextPromptWouldPassTheBudget()
    {
        // Prompts 300, 600, 900: after the third, the next is expected at 1,200, over a budget of 1,000.
        var client = await RunAsync(budget: 1_000, parent: "sess_puls#1");

        Assert.That(client.Requests.Take(3).Select(r => r.Options?.ToolMode), Is.All.Not.EqualTo(ChatToolMode.None));
        Assert.That(client.Requests[3].Options?.ToolMode, Is.EqualTo(ChatToolMode.None));
        Assert.That(client.Requests[3].Options?.Tools, Is.Not.Empty,
            "the tool list stays the same (thinking is bound to it)");
    }

    /// <summary>
    /// The person's own chat is never cut short, however big its prompt gets.
    /// </summary>
    [Test]
    public async Task TheUsersOwnSession_HasNoBudget()
    {
        var client = await RunAsync(budget: 1_000, parent: null);

        Assert.That(client.Requests.Select(r => r.Options?.ToolMode), Is.All.Not.EqualTo(ChatToolMode.None));
    }

    /// <summary>
    /// A budget of zero turns the limit off, even for a subagent.
    /// </summary>
    [Test]
    public async Task ABudgetOfZero_IsOff()
    {
        var client = await RunAsync(budget: 0, parent: "sess_puls#1");

        Assert.That(client.Requests.Select(r => r.Options?.ToolMode), Is.All.Not.EqualTo(ChatToolMode.None));
    }

    /// <summary>
    /// The default budget stays a round's worth below where the long-prompt price starts.
    /// </summary>
    [Test]
    public void TheDefaultBudget_LeavesRoomUnderTheLongPromptPrice()
    {
        // The forced last request still carries the last round's tool results, so the budget sits below the price step
        // with room for a round: at the step itself, that request would be priced at the long rate.
        var prices = PriceTable.Load(Path.Combine(TestPaths.RepoRoot, "demos/louis-agent/config", "prices.json"));
        long step = prices.Find(new LlmOptions().Model)!.LongPrompt!.AboveTokens;

        Assert.That(step - 20_000, Is.GreaterThanOrEqualTo(new DelegationLimits().SubSessionPromptBudget));
    }

    /// <summary>The budget is its setting; left out, you get the default, and 0 turns it off.</summary>
    [TestCase(null, 80_000)]
    [TestCase("60000", 60_000)]
    [TestCase("0", 0)]
    public void TheBudget_ComesFromItsSetting(string? value, int expected) =>
        Assert.That(BoundSettings.Limits(("Delegation:SubSessionPromptBudget", value)).Delegation
            .SubSessionPromptBudget, Is.EqualTo(expected));

    /// <summary>A budget that isn't a number stops the host at start, rather than falling back in silence.</summary>
    [Test]
    public void ABudgetThatIsntANumber_StopsTheStart() =>
        Assert.That(() => BoundSettings.Limits(("Delegation:SubSessionPromptBudget", "lots")),
            Throws.InstanceOf<Exception>());
}
