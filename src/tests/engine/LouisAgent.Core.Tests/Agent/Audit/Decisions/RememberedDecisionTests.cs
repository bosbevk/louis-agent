using System.Text.Json;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Agent.Audit.Decisions.AskingChat;

namespace LouisAgent.Core.Tests.Agent.Audit.Decisions;

/// <summary>
/// A call the person approved for the rest of the chat, asked about again, is answered by the engine from that
/// approval: its remembered line points at the first request and says who gave that answer, and the call's own line
/// names the first request too, in a chat brought back from its saved history as well. A remembered line the record
/// can't take stops the call it would let run.
/// </summary>
public class RememberedDecisionTests
{
    /// <summary>An account the host named around the first answer.</summary>
    private static readonly TurnPrincipal Answerer = new(PrincipalKind.Account, "tenant-1/user-7");

    /// <summary>
    /// The second send is written as asked, then as remembered from the first request before it runs, and its call
    /// line names that first request.
    /// </summary>
    [Test]
    public async Task ASecondSend_IsAskedThenRemembered_AndRunsUnderTheFirstRequest()
    {
        var chat = await ApprovedForThisChatAsync();
        string first = chat.RequestFor("c1");
        int? ranWhenWritten = null;
        chat.Sink.OnDecision = line =>
        {
            if (line.Decided == DecisionKind.Remembered) ranWhenWritten = chat.Tools.Sent.Count;
        };

        await chat.StreamAsync("send it again");

        var lines = chat.Sink.Decisions.Where(line => line.Call == "c2").ToList();
        Assert.That(lines.Select(line => line.Decided),
            Is.EqualTo(new[] { DecisionKind.Asked, DecisionKind.Remembered }));
        Assert.Multiple(() =>
        {
            Assert.That((lines[1].Request, lines[1].FirstRequest), Is.EqualTo((chat.RequestFor("c2"), first)));
            Assert.That(lines[1].Attribution.Authority, Is.EqualTo(AuditAuthority.OfRemembered(first)));
            Assert.That(lines[1].AnsweredAt, Is.Null);
            Assert.That(ranWhenWritten, Is.EqualTo(1), "written after the remembered call ran");
            Assert.That(CallLineOf(chat, "c2").Attribution.Authority, Is.EqualTo(AuditAuthority.OfRemembered(first)));
            Assert.That(chat.Tools.Sent, Is.EqualTo(new[] { "hello", "hello" }));
        });
    }

    /// <summary>A chat brought back from its saved history points at the same first request.</summary>
    [Test]
    public async Task ARestoredChat_PointsAtTheSameFirstRequest()
    {
        var chat = await ApprovedForThisChatAsync();
        string first = chat.RequestFor("c1");

        Conversation restored = Restored(chat);
        await foreach (var _ in chat.Engine.StreamPromptAsync(restored, "send it again"))
        {
        }

        AuditEvent.Decision? remembered =
            chat.Sink.Decisions.SingleOrDefault(line => line.Decided == DecisionKind.Remembered);
        Assert.That(remembered, Is.Not.Null, "the remembered approval wasn't written");
        Assert.Multiple(() =>
        {
            Assert.That(remembered!.FirstRequest, Is.EqualTo(first));
            Assert.That(CallLineOf(chat, "c2").Attribution.Authority, Is.EqualTo(AuditAuthority.OfRemembered(first)));
        });
    }

    /// <summary>
    /// A remembered line says who gave the first answer, as the host named them around it, not whom the turn that
    /// asked again is for.
    /// </summary>
    [Test]
    public async Task ARememberedLine_SaysWhoGaveTheFirstAnswer()
    {
        var chat = await ApprovedForThisChatAsync(Answerer);

        using (TurnPrincipal.Use(new TurnPrincipal(PrincipalKind.SharedKey, "ops-key")))
            await chat.StreamAsync("send it again");

        AuditEvent.Decision? remembered =
            chat.Sink.Decisions.SingleOrDefault(line => line.Decided == DecisionKind.Remembered);
        Assert.That(remembered?.Attribution.Principal,
            Is.EqualTo(new AuditPrincipal(PrincipalKind.Account, "tenant-1/user-7")));
    }

    /// <summary>
    /// In a chat brought back from its saved history, a remembered line names no one, not the turn's caller: the saved
    /// history doesn't hold who gave the first answer, which that answer's own line says.
    /// </summary>
    [Test]
    public async Task ARestoredChat_RemembersWithNoOneNamed()
    {
        var chat = await ApprovedForThisChatAsync(Answerer);
        Conversation restored = Restored(chat);

        using (TurnPrincipal.Use(new TurnPrincipal(PrincipalKind.SharedKey, "ops-key")))
            await foreach (var _ in chat.Engine.StreamPromptAsync(restored, "send it again"))
            {
            }

        AuditEvent.Decision? remembered =
            chat.Sink.Decisions.SingleOrDefault(line => line.Decided == DecisionKind.Remembered);
        Assert.That(remembered, Is.Not.Null, "the remembered approval wasn't written");
        Assert.That(remembered!.Attribution.Principal, Is.EqualTo(AuditPrincipal.Unattributed));
    }

    /// <summary>
    /// A remembered line the record can't take stops the turn with the audit's error, and the call it would let run
    /// never runs.
    /// </summary>
    [Test]
    public async Task ARememberedLineTheRecordCantTake_StopsTheTurn_AndTheCallNeverRuns()
    {
        var chat = await ApprovedForThisChatAsync();
        chat.Sink.FailsDecision = DecisionKind.Remembered;

        var stopped = Assert.ThrowsAsync<AuditUnavailableException>(() => chat.StreamAsync("send it again"));

        Assert.Multiple(() =>
        {
            Assert.That(stopped?.Message, Does.Contain("the decision couldn't be written"));
            Assert.That(chat.Tools.Sent, Is.EqualTo(new[] { "hello" }), "the remembered call ran");
        });
    }

    /// <summary>
    /// A chat whose first send the person approved for the rest of it, answered as the host named
    /// <paramref name="answerer"/>, and run; its model then sends the same note again, under another call id.
    /// </summary>
    private static async Task<AskingChat> ApprovedForThisChatAsync(TurnPrincipal? answerer = null)
    {
        var chat = new AskingChat(Calls(Send("c1")), Done(), Calls(Send("c2")), Done());
        await chat.StreamAsync("send hello");
        using (TurnPrincipal.Use(answerer))
            chat.Answer("c1", ApprovalChoice.ApprovedForThisChat);
        await chat.ResumeAsync();
        return chat;
    }

    /// <summary>The start line of this call; the test fails when it never ran.</summary>
    private static AuditEvent.ToolCall CallLineOf(AskingChat chat, string callId) =>
        chat.Sink.Records.FirstOrDefault(line => line.Call == callId)
        ?? throw new AssertionException($"call {callId} never ran");

    /// <summary>The chat brought back from its messages written and read as JSON, as the store keeps them.</summary>
    private static Conversation Restored(AskingChat chat)
    {
        string written = JsonSerializer.Serialize(chat.Conversation.Messages.Skip(1), AIJsonUtilities.DefaultOptions);
        var read = JsonSerializer.Deserialize<List<ChatMessage>>(written, AIJsonUtilities.DefaultOptions) ?? [];
        return chat.Engine.ResumeConversation(chat.Conversation.Messages[0].Text, savedTools: null, read);
    }
}
