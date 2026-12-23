using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Api.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Prompting.Providers;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Tests.Sessions;

/// <summary>
/// The engine's typed commands, <c>/help</c> and <c>/approve</c> among them, are the operator's: a site visitor's chat,
/// which the open door admitted and tagged, sends them to the model as words.
/// </summary>
public class TurnCommandsTests
{
    /// <summary>A visitor's chat: opened through the open door, tagged for the ledger as the door's.</summary>
    private static readonly UsageTags Visitors = new(null, null, OpenDoor.LedgerService);

    /// <summary>
    /// What came back, and whether the model was asked at all, for one message in a session so tagged.
    /// </summary>
    private static async Task<(bool Asked, string Streamed)> SendAsync(string message, UsageTags tags)
    {
        bool asked = false;
        var model = new FakeChatClient(_ =>
        {
            asked = true;
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, "The model's answer."));
        });
        var engine = AgentEngine
            .CreateBuilder(new CompositeSkillProvider(), model, TestPaths.Agent(), new EngineLimits())
            .WithToolsets([]).WithUsage(new ListUsageSink()).WithAudit(InMemoryAuditSink.Shared).Build();
        var session = new AgentSession("sess_commands", engine, [], 0, tags,
            new SubSessionRegistry(new DelegationLimits()), new ApiLimits());
        Assert.That(session.TryStartTurn(CancellationToken.None, out var turn), Is.True);

        var streamed = new List<string>();
        await foreach (var item in TurnStream.StreamTurnAsync(engine, session, message, turn)) streamed.Add(item.Data);
        return (asked, string.Concat(streamed));
    }

    /// <summary>A visitor's command is a message like any other: the model answers it, not the engine.</summary>
    [TestCase("/approve", "Usage: /approve")]
    [TestCase("/help", "/help: lists what you can type")]
    [TestCase("/usgae", "did you mean /usage?")]
    public async Task AVisitorsCommand_GoesToTheModel(string command, string enginesAnswer)
    {
        var (asked, streamed) = await SendAsync(command, Visitors);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.True);
            Assert.That(streamed, Does.Contain("The model's answer."));
            Assert.That(streamed, Does.Not.Contain(enginesAnswer));
        });
    }

    /// <summary>The operator's command is answered by the engine at once, and the model isn't asked.</summary>
    [TestCase("/approve", "Usage: /approve")]
    [TestCase("/help", "/help: lists what you can type")]
    [TestCase("/usgae", "did you mean /usage?")]
    public async Task TheOperatorsCommand_IsAnsweredByTheEngine(string command, string enginesAnswer)
    {
        var (asked, streamed) = await SendAsync(command, UsageTags.None);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.False);
            Assert.That(streamed, Does.Contain(enginesAnswer));
        });
    }

    /// <summary>A command's word sent with a file is a message about that file, typed right or wrong.</summary>
    [TestCase("/usage")]
    [TestCase("/usgae")]
    public async Task ACommandSentWithAFile_GoesToTheModel(string command)
    {
        var note = new AttachmentRequest("notes.md", "Melktert on Sunday.");
        var message = new SendMessageRequest(command, [note]);

        var (asked, streamed) = await SendAsync(TurnStream.BuildPrompt(message, new ApiLimits()), UsageTags.None);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.True);
            Assert.That(streamed, Does.Contain("The model's answer."));
        });
    }
}
