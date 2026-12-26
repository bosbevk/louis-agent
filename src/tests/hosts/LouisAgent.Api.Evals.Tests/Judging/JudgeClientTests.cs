using LouisAgent.Api.Evals;
using LouisAgent.Api.Evals.Config;
using LouisAgent.Api.Testing;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Llm;
using LouisAgent.Core.Pricing.Prices;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Evals.Tests.Judging;

/// <summary>
/// The judge's client: each request asks the site's budgets first, as the agent's do, and is recorded
/// in the host's own ledger and running total, never a second ledger of its own, so a run's budget sees what judging
/// spent.
/// </summary>
public class JudgeClientTests
{
    private static ChatMessage[] Mark => [new(ChatRole.User, "Is it met?")];

    /// <summary>A factory that hands back the one fake model, whatever is asked for.</summary>
    private sealed class OneModel(IChatClient model) : ILlmClientFactory
    {
        /// <summary>The fake model.</summary>
        public IChatClient Create(LlmOptions options) => model;
    }

    /// <summary>A check that stops every request at a run's budget.</summary>
    private sealed class RunBudgetReached : IBudgetCheck
    {
        /// <summary>Stop, always.</summary>
        public ValueTask<BudgetVerdict> BeforeAsync(UsageScope scope, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new BudgetVerdict(new BudgetReached("eval-run", 0.31m, 0.30m, null), []));
    }

    /// <summary>The judge's client over a host whose ledger is this running total, thinking as it's told.</summary>
    private static IChatClient JudgeOver(FakeChatClient model, SpendTally spending,
        ThinkingEffort? thinking = null)
    {
        var evals = new EvalsOptions
        {
            JudgeProfile = "anthropic",
            JudgeThinking = thinking
        };
        var judge = evals.JudgeLlm(Anthropic());
        return EvalsStartup.JudgeClient(ApiTestHost.BareHost() with { Spending = spending }, judge,
            new OneModel(model));
    }

    /// <summary>A host whose one profile is Anthropic's, its thinking left to the provider's own.</summary>
    private static LlmSettings Anthropic() => new()
    {
        Profile = "anthropic",
        Profiles = new Dictionary<string, LlmOptions> { ["anthropic"] = new() }
    };

    /// <summary>At a budget the judge's request is never sent.</summary>
    [Test]
    public void AtABudget_TheJudgesRequestIsNeverSent()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "met")));
        var judge = JudgeOver(model, new SpendTally(new ListUsageSink(), TimeProvider.System, PriceTable.Empty));
        using var grading = UsageScope.Begin(UsagePurpose.Grading, check: new RunBudgetReached());

        Assert.ThrowsAsync<BudgetReachedException>(() => judge.GetResponseAsync(Mark));
        Assert.That(model.Requests, Is.Empty);
    }

    /// <summary>A judge's request is written through the host's own ledger, so the running total counts it.</summary>
    [Test]
    public async Task AJudgesRequest_IsRecordedThroughTheHostsLedger()
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "met")));
        var ledger = new ListUsageSink();
        var judge = JudgeOver(model, new SpendTally(ledger, TimeProvider.System, PriceTable.Empty));
        using var grading = UsageScope.Begin(UsagePurpose.Grading, tags: new UsageTags("task", "run-1", null));

        await judge.GetResponseAsync(Mark);

        Assert.That(ledger.Records.Select(record => (record.Purpose, record.Run)),
            Is.EqualTo(new[] { (UsagePurpose.Grading, "run-1") }));
    }

    /// <summary>
    /// Every request the judge sends thinks as its own setting says: on Anthropic's, with none, at medium.
    /// </summary>
    [TestCase(ThinkingEffort.High, ReasoningEffort.High)]
    [TestCase(null, ReasoningEffort.Medium)]
    public async Task TheJudge_ThinksAsItsOwnSettingSays(ThinkingEffort? thinking, ReasoningEffort sent)
    {
        var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "met")));
        var judge = JudgeOver(model, new SpendTally(new ListUsageSink(), TimeProvider.System, PriceTable.Empty), thinking);
        using var grading = UsageScope.Begin(UsagePurpose.Grading);

        await judge.GetResponseAsync(Mark);

        Assert.That(model.Requests.Single().Options?.Reasoning?.Effort, Is.EqualTo(sent));
    }
}
