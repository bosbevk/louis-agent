using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Arguments;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;
using static LouisAgent.Core.Tests.Agent.Audit.Decisions.AskingChat;

namespace LouisAgent.Core.Tests.Agent.Audit.Decisions;

/// <summary>
/// Every request for approval is on the record before the person is shown it: one asked line per request, naming the
/// request, the model's call, the policy and the arguments, a call beside it that needs no approval included; a
/// request the record can't take, or one about something other than a function's call, stops the turn, and nothing is
/// shown or run.
/// </summary>
public class AskedDecisionTests
{
    /// <summary>A streamed ask is on the record before the update carrying it reaches the host.</summary>
    [Test]
    public async Task AStreamedAsk_IsWrittenBeforeTheHostIsShownIt()
    {
        var chat = new AskingChat(Calls(Send("c1")), Done());

        var turn = await chat.StreamAsync("send hello");

        Assert.Multiple(() =>
        {
            Assert.That(RequestsIn(turn), Has.Count.EqualTo(1));
            Assert.That(chat.ShownUnrecorded, Is.Empty, "a request was shown before its line was written");
            Assert.That(chat.Sink.Decisions, Has.Count.EqualTo(1));
        });
    }

    /// <summary>A whole reply's ask is on the record before the chat's history holds the request.</summary>
    [Test]
    public async Task AWholeReplysAsk_IsWrittenBeforeTheChatHoldsIt()
    {
        var chat = new AskingChat(Calls(Send("c1")), Done());
        bool? heldWhenWritten = null;
        chat.Sink.OnDecision = _ => heldWhenWritten = chat.HoldsARequest;

        await chat.ProcessAsync("send hello");

        Assert.Multiple(() =>
        {
            Assert.That(heldWhenWritten, Is.False, "the ask was not written, or written after the chat held it");
            Assert.That(chat.HoldsARequest, Is.True);
        });
    }

    /// <summary>
    /// The asked line names the request, the model's call, the turn and the policy that asked, and keeps the call's
    /// arguments as its own line would, under the configured key.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task TheAskedLine_HoldsTheRequestTheCallThePolicyAndTheArguments(bool streamed)
    {
        var chat = new AskingChat(Calls(Send("c1")), Done());

        using (UsageScope.Begin(host: "api", session: "s-1", turn: 2))
            await chat.SayAsync("send hello", streamed);

        AuditEvent.Decision? line = chat.AskedFor("c1");
        Assert.That(line, Is.Not.Null, "the request wasn't written as asked");
        Assert.Multiple(() =>
        {
            Assert.That((line!.Tool, line.Request), Is.EqualTo(("Send", chat.RequestFor("c1"))));
            Assert.That((line.Session, line.Turn, line.Host), Is.EqualTo(("s-1", (int?)2, "api")));
            Assert.That(line.Attribution.Authority, Is.EqualTo(AuditAuthority.OfPolicy(nameof(DeskPolicy))));
            Assert.That(line.Arguments, Is.EqualTo(new[] { new AuditArgument("note", AuditValueKind.Text, "hello") }));
            Assert.That(line.HashKeyId, Is.EqualTo(chat.HashKey.Id));
            Assert.That(chat.Sink.Records, Is.Empty, "an asked call ran");
        });
    }

    /// <summary>
    /// A call approved for this chat, made again, is held back from the person and answered by the engine, and is
    /// still written as asked first.
    /// </summary>
    [Test]
    public async Task ACallApprovedForThisChat_IsStillWrittenAsAsked()
    {
        var chat = new AskingChat(Calls(Send("c1")), Done(), Calls(Send("c2")), Done());
        await chat.StreamAsync("send hello");
        chat.Answer("c1", ApprovalChoice.ApprovedForThisChat);
        await chat.ResumeAsync();

        var again = await chat.StreamAsync("again");

        Assert.Multiple(() =>
        {
            Assert.That(RequestsIn(again), Is.Empty, "the remembered request was shown");
            Assert.That(chat.Tools.Sent, Is.EqualTo(new[] { "hello", "hello" }));
            Assert.That(chat.Sink.Decisions.Where(line => line.Decided == DecisionKind.Asked)
                .Select(line => line.Call), Is.EqualTo(new[] { "c1", "c2" }));
        });
    }

    /// <summary>
    /// A request the record can't take stops the turn with the audit's error: the person is shown nothing, the chat
    /// keeps no request, and nothing runs.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void AnAskTheRecordCantTake_StopsTheTurn_AndNothingIsShownOrRun(bool streamed)
    {
        var chat = new AskingChat(Calls(Send("c1")), Done());
        chat.Sink.Ready = false;
        var shown = new List<ChatResponseUpdate>();

        var stopped = StoppedTurn(chat, streamed, shown);

        Assert.Multiple(() =>
        {
            Assert.That(stopped?.Message, Does.Contain("the audit can't take a record"));
            Assert.That(RequestsIn(shown), Is.Empty, "the request was shown");
            Assert.That(chat.HoldsARequest, Is.False, "the chat kept the request");
            Assert.That(chat.Tools.Sent, Is.Empty);
        });
    }

    /// <summary>
    /// A request about a call that isn't a function's, such as a hosted server's tool, can't say what it would run,
    /// so it stops the turn with the audit's error, naming the request and the call's type: nothing is shown or kept.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void ARequestNotAboutAFunctionCall_StopsTheTurn_AndNothingIsShownOrKept(bool streamed)
    {
        var hosted = new ToolApprovalRequestContent("r9", new McpServerToolCallContent("c9", "search", "server"));
        var chat = new AskingChat(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [hosted])), Done());
        var shown = new List<ChatResponseUpdate>();

        var stopped = StoppedTurn(chat, streamed, shown);

        Assert.Multiple(() =>
        {
            Assert.That(stopped?.Message,
                Does.Contain($"r9 is about a {nameof(McpServerToolCallContent)}, which isn't a function call"));
            Assert.That(RequestsIn(shown), Is.Empty, "the request was shown");
            Assert.That(chat.HoldsARequest, Is.False, "the chat kept the request");
            Assert.That(chat.Sink.Decisions, Is.Empty);
        });
    }

    /// <summary>A call that needs no approval, asked about beside one that does, writes its own asked line.</summary>
    [Test]
    public async Task AFreeCallBesideAnAskedOne_WritesItsOwnAskedLine()
    {
        var chat = new AskingChat(Calls(Send("c1"), Bare("c2", nameof(DeskTools.Peek))), Done());

        await chat.StreamAsync("look, then send");

        AuditEvent.Decision? peek = chat.AskedFor("c2");
        Assert.That(peek, Is.Not.Null, "the free call wasn't written as asked");
        Assert.Multiple(() =>
        {
            Assert.That(chat.ShownUnrecorded, Is.Empty);
            Assert.That((peek!.Tool, peek.Request), Is.EqualTo(("Peek", chat.RequestFor("c2"))));
            Assert.That(peek.Attribution.Authority, Is.EqualTo(AuditAuthority.OfPolicy(nameof(DeskPolicy))));
        });
    }

    /// <summary>
    /// A refused tool's call, asked about beside a call that needs approval, is written as asked; approved, it is
    /// written as approved, then as refused, and never runs.
    /// </summary>
    [Test]
    public async Task ARefusedCallBesideAnAskedOne_IsAsked_ThenApprovedIsRefused()
    {
        var chat = new AskingChat(Calls(Send("c1"), Bare("c2", nameof(DeskTools.Wipe))), Done());
        await chat.StreamAsync("send, then wipe");
        chat.Answer("c1", ApprovalChoice.Approved);
        chat.Answer("c2", ApprovalChoice.Approved);

        await chat.ResumeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(chat.Sink.Decisions.Where(line => line.Call == "c2").Select(line => line.Decided),
                Is.EqualTo(new[] { DecisionKind.Asked, DecisionKind.Approved, DecisionKind.Refused }));
            Assert.That(chat.Tools.Wiped, Is.Zero, "the refused tool ran");
            Assert.That(chat.Sink.Records.Select(line => line.Tool).Distinct(), Is.EqualTo(new[] { "Send" }));
        });
    }

    /// <summary>
    /// The person writes, and the turn, streamed into <paramref name="shown"/> or read whole, stops with the audit's
    /// error, which is handed back.
    /// </summary>
    private static AuditUnavailableException? StoppedTurn(AskingChat chat, bool streamed,
        List<ChatResponseUpdate> shown) =>
        Assert.ThrowsAsync<AuditUnavailableException>(async () =>
        {
            if (!streamed)
            {
                await chat.ProcessAsync("send hello");
                return;
            }

            await foreach (var update in chat.Engine.StreamPromptAsync(chat.Conversation, "send hello"))
                shown.Add(update);
        });
}
