using LouisAgent.Abstractions.Tools;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Api.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Usage.Records;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// A session's replay is the one in force while its turn runs, as its place is, since the browser reads
/// SessionReplay.Current on every call. A tool that reports it shows what the turn saw.
/// </summary>
public class TurnReplayTests
{
    /// <summary>A tool that says which recorded trial the turn is in.</summary>
    private sealed class WhichTrialTools
    {
        /// <summary>The replay in force, or none.</summary>
        [System.ComponentModel.Description("Says which recorded trial this turn reads or writes")]
        [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = false)]
        public string WhichTrial() => SessionReplay.Current is { } replay ? $"{replay.Web}:{replay.Of}" : "none";
    }

    /// <summary>One turn of a session with this replay, which asks the tool, streamed and given back.</summary>
    private static async Task<string> RunTurnAsync(SessionReplay? replay)
    {
        var model = new FakeChatClient(
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                [new FunctionCallContent("call_1", "WhichTrial", new Dictionary<string, object?>())])),
            _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [new TextContent("done")])));
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([new WhichTrialTools()]).WithUsage(new ListUsageSink()).WithAudit(InMemoryAuditSink.Shared)
            .Build();
        var session = new AgentSession("sess_replay", engine, [TestToolset.Web.Wire()], 0, UsageTags.None,
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits(),
            replay: replay);
        Assert.That(session.TryStartTurn(CancellationToken.None, out var turn), Is.True);

        var written = new List<string>();
        await foreach (var item in TurnStream.StreamTurnAsync(engine, session, "Which trial?", turn))
            written.Add(item.Data ?? "");
        Assert.That(SessionReplay.Current, Is.Null, "the turn leaves nothing behind in the caller's flow");
        return string.Join("\n", written);
    }

    /// <summary>A session's replay is the one its turn's tool sees.</summary>
    [Test]
    public async Task ASessionsReplay_IsInForceWhileItsTurnRuns()
    {
        string stream = await RunTurnAsync(new SessionReplay(WebReplayMode.Record, "run_1:puls-cook:1/bobotie", false));

        Assert.That(stream, Does.Contain("Record:run_1:puls-cook:1/bobotie"));
    }

    /// <summary>A session with no replay runs its turn with none.</summary>
    [Test]
    public async Task ASessionWithNoReplay_RunsItsTurnWithNone()
    {
        string stream = await RunTurnAsync(null);

        Assert.That(stream, Does.Contain("none").And.Not.Contain("Record:"));
    }
}
