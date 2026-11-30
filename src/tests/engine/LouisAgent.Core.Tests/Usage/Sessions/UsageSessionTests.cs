using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Sessions;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Usage.Sessions;

/// <summary>A host's session sums its turns, for the usage line's session total and for /usage.</summary>
public class UsageSessionTests
{
    /// <summary>A request's record at the cost given.</summary>
    private static UsageRecord Record(decimal cost) => new(
        At: DateTimeOffset.UtcNow, Round: 1, Purpose: UsagePurpose.Turn, Host: "cli", Session: "s", Turn: 1, Task: null,
        Run: null, Service: null, Model: "claude-haiku-5-5", Tokens: new UsageTokens(1_000, 0, 0, 100, null),
        DurationMs: 1,
        Stop: "stop", Cost: new UsageCost("USD", cost, "2026-10-10"));

    /// <summary>A turn's line shows the turn, and the session so far.</summary>
    [Test]
    public void EndTurn_LineHasTheTurnAndTheSessionSoFar()
    {
        var session = new UsageSession();

        string? first = session.EndTurn([Record(0.01m)]);
        string? second = session.EndTurn([Record(0.02m), Record(0.02m)]);

        Assert.That(first, Is.EqualTo("turn: 1 request · 1.1k tokens · $0.01 · session $0.01"));
        Assert.That(second, Is.EqualTo("turn: 2 requests · 2.2k tokens · $0.04 · session $0.05"));
        Assert.That(session.Records, Has.Count.EqualTo(3));
    }

    /// <summary>A turn that asked another agent counts that agent's requests too.</summary>
    [Test]
    public void EndTurn_ATurnThatDelegated_CountsTheSubagentsRequests()
    {
        // The roll-up is one of the turn's records, so the line and the session total include the
        // subagent's 3 requests, 10,200 tokens and $0.0123 without this class knowing about sub-sessions.
        var session = new UsageSession();
        UsageRecord rollUp = Record(0.0123m) with
        {
            Purpose = UsagePurpose.SubSession,
            Round = 0,
            Model = "sub-session:puls",
            Stop = "sub_session",
            Requests = 3,
            Tokens = new UsageTokens(1_000, 0, 9_000, 200, null),
        };

        string? line = session.EndTurn([Record(0.01m), rollUp]);

        Assert.That(line, Is.EqualTo("turn: 4 requests · 11k tokens (9k cached) · $0.022 · session $0.022"));
    }

    /// <summary>A turn that asked the model nothing gets no line and adds nothing.</summary>
    [Test]
    public void EndTurn_NoRequests_NoLineAndNothingAdded()
    {
        var session = new UsageSession();

        Assert.That(session.EndTurn([]), Is.Null);
        Assert.That(session.Records, Is.Empty);
    }

    /// <summary>The records read out are a copy, which later turns don't change.</summary>
    [Test]
    public void Records_IsASnapshot()
    {
        var session = new UsageSession();
        session.EndTurn([Record(0.01m)]);
        var before = session.Records;

        session.EndTurn([Record(0.01m)]);

        Assert.That(before, Has.Count.EqualTo(1));
    }

    /// <summary>After two turns on the engine, the session's total covers both.</summary>
    [Test]
    public async Task TwoEngineTurns_SessionTotalCoversBoth()
    {
        // How the CLI uses it: one scope per turn, the session collects each turn's records when it ends.
        static ChatResponse Reply() => new(new ChatMessage(ChatRole.Assistant, "ok"))
        {
            Usage = new UsageDetails
            {
                InputTokenCount = 1_000,
                OutputTokenCount = 100
            },
        };

        var engine = AgentEngine.CreateBuilder(new MarkdownSkillProvider(TestPaths.SampleSkills),
            new FakeChatClient(_ => Reply(), _ => Reply()), TestPaths.Agent()).WithUsage(new ListUsageSink()).Build();
        var history = engine.StartConversation();
        var session = new UsageSession();

        for (int turn = 1; turn <= 2; turn++)
        {
            using var usage = UsageScope.Begin(host: "cli", session: "s", turn: turn);
            await engine.ProcessPromptAsync(history, "hi");
            session.EndTurn(usage.Records);
        }

        Assert.That(session.Records.Select(r => r.Turn), Is.EqualTo(new int?[] { 1, 2 }));
        Assert.That(engine.HandleUserCommand("/usage", session.Records),
            Does.StartWith("Session usage: 2 requests · 2.2k tokens"));
    }

    /// <summary>USAGE_IN_CHAT is off unless it says true, in any case.</summary>
    [TestCase(null, false)]
    [TestCase("true", true)]
    [TestCase("True", true)]
    [TestCase("false", false)]
    [TestCase("yes", false)]
    public void UsageInChatSetting_IsOffUnlessTrue(string? value, bool expected)
    {
        // Rider's chat gets the usage line only when asked for; anything but "true" leaves it out.
        var options =
            LouisAgent.Core.Config.AgentOptions.FromEnvironment(name => name == "USAGE_IN_CHAT" ? value : null);

        Assert.That(options.UsageInChat, Is.EqualTo(expected));
    }

    /// <summary>An engine records usage only when it was given a ledger.</summary>
    [Test]
    public void RecordsUsage_OnlyWithASink()
    {
        var skills = new MarkdownSkillProvider(TestPaths.SampleSkills);

        var recorded = AgentEngine.CreateBuilder(skills, new FakeChatClient(), TestPaths.Agent())
            .WithUsage(new ListUsageSink()).Build();
        var unrecorded = AgentEngine.CreateBuilder(skills, new FakeChatClient(), TestPaths.Agent()).Build();

        Assert.That(recorded.RecordsUsage, Is.True);
        Assert.That(unrecorded.RecordsUsage, Is.False);
    }
}
