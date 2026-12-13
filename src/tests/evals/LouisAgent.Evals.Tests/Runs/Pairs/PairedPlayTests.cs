using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Evals.Contracts.Api;
using LouisAgent.Evals.Contracts.Runs;
using LouisAgent.Evals.Contracts.Runs.Models;
using LouisAgent.Evals.Files;
using LouisAgent.Evals.Grading;
using LouisAgent.Evals.Runs;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Time.Testing;
using static LouisAgent.Evals.Tests.Runs.FakeSessionsApi;

namespace LouisAgent.Evals.Tests.Runs.Pairs;

/// <summary>
/// A run that was asked for a model and an effort opens every session it plays on that pair, and keeps the pair it was
/// asked for beside the model it resolved to; a run that named none sends none.
/// </summary>
public class PairedPlayTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 13, 4, 30, 12, TimeSpan.Zero);
    private static readonly ResolvedModel OnSonnet = new("anthropic", "claude-sonnet-5-5", "low");
    private static readonly AgentAddress Guide = new("louis-agent-guide", null);

    /// <summary>The guide's eval of two conversations, one turn each, checked by a fact alone.</summary>
    private static readonly EvalFile TwoConversations = new(Guide,
    [
        new Conversation("guide-what-is", [new Turn("What is louis-agent?") { Facts = [Fact.Parse("no-error")] }]),
        new Conversation("guide-pricing", [new Turn("What does it cost?") { Facts = [Fact.Parse("no-error")] }])
    ]);

    /// <summary>A play of a trial that names a pair opens its one session on that pair.</summary>
    [Test]
    public async Task ATrialOnAPair_OpensItsSession_OnThatPair()
    {
        var api = new FakeSessionsApi(Answered("Yes."));
        var trial = new RunTrial("20261213-043012-guide", "guide-what-is", 1, Model: "sonnet", Effort: "low");

        await Player(api).PlayAsync(Guide, TwoConversations.Conversations[0], trial);

        Assert.That(api.Opened().Single(), Does.Contain("\"model\":\"sonnet\"").And.Contain("\"effort\":\"low\""));
    }

    /// <summary>A play of a trial that names none sends no pair, so the session opens on the host's own.</summary>
    [Test]
    public async Task ATrialOnNoPair_OpensItsSession_WithNone()
    {
        var api = new FakeSessionsApi(Answered("Yes."));
        var trial = new RunTrial("20261213-043012-guide", "guide-what-is", 1);

        await Player(api).PlayAsync(Guide, TwoConversations.Conversations[0], trial);

        Assert.That(api.Opened().Single(), Does.Contain("\"model\":null").And.Contain("\"effort\":null"));
    }

    /// <summary>The runner hands every play the pair its run was asked for, each conversation and each repeat.</summary>
    [Test]
    public async Task ARunOnAPair_OpensEverySession_OnIt()
    {
        var api = new FakeSessionsApi(Enumerable.Repeat(Answered("Yes."), 6).ToArray());
        var started = Run() with
        {
            Repeats = 3,
            AskedModel = "sonnet",
            AskedEffort = "low"
        };

        await Runner(api).RunAsync(started, TwoConversations, _ => Task.CompletedTask);

        Assert.That(api.Opened(), Has.Count.EqualTo(6));
        Assert.That(api.Opened(),
            Has.All.Contain("\"model\":\"sonnet\"").And.All.Contain("\"effort\":\"low\""));
    }

    /// <summary>A run that was asked for none opens every session with none.</summary>
    [Test]
    public async Task ARunOnNoPair_OpensEverySession_WithNone()
    {
        var api = new FakeSessionsApi(Answered("Yes."), Answered("Yes."));

        await Runner(api).RunAsync(Run(), TwoConversations, _ => Task.CompletedTask);

        Assert.That(api.Opened(), Has.All.Contain("\"model\":null").And.All.Contain("\"effort\":null"));
    }

    /// <summary>A run in short says the pair it was asked for, and none when it was asked for none.</summary>
    [Test]
    public void ARunInShort_SaysThePairItWasAskedFor()
    {
        var asked = RunRow.Of(Run() with
        {
            AskedModel = "sonnet",
            AskedEffort = "low"
        });
        var none = RunRow.Of(Run());

        Assert.That((asked.AskedModel, asked.AskedEffort), Is.EqualTo(("sonnet", "low")));
        Assert.That((none.AskedModel, none.AskedEffort), Is.EqualTo(((string?)null, (string?)null)));
    }

    /// <summary>A run as it starts, on sonnet, asked for nothing.</summary>
    private static EvalRun Run() =>
        new("20261213-043012-guide", "guide", "louis-agent-guide", OnSonnet, OnSonnet, RunKind.Live, 1, Started, []);

    /// <summary>The player over this API, its judge never asked, since every turn is checked by a fact.</summary>
    private static ConversationPlayer Player(FakeSessionsApi api) =>
        new(api.Client(), api.Pages(), new Judge(new FakeChatClient()));

    /// <summary>The runner over this API.</summary>
    private static EvalRunner Runner(FakeSessionsApi api) =>
        new(Player(api), new FakeTimeProvider(Started.AddMinutes(2)));
}
