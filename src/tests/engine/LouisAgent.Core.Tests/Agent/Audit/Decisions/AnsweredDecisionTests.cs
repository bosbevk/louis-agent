using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Arguments;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Records.Decisions;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using static LouisAgent.Core.Tests.Agent.Audit.Decisions.AskingChat;

namespace LouisAgent.Core.Tests.Agent.Audit.Decisions;

/// <summary>
/// A person's answers are on the record when they take effect, as the set goes on or is written over, before the model
/// is asked and before any call they approve runs: what was decided, who answered and when. An approved call's own
/// line names the request whose answer let it; an answer the record can't take stops the turn, its call never runs,
/// and it goes on the record late with a later turn, which it never stops; a chat brought back from its saved history
/// writes nothing for the answers it already holds.
/// </summary>
public class AnsweredDecisionTests
{
    /// <summary>An account the host named around an answer.</summary>
    private static readonly TurnPrincipal Answerer = new(PrincipalKind.Account, "tenant-1/user-7");

    /// <summary>
    /// An approved call reaches its tool's audit with the model's call id, so its line names the request whose answer
    /// let it run.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AnApprovedCall_NamesTheRequestWhoseAnswerLetItRun(bool streamed)
    {
        var chat = new AskingChat(Calls(Send("c1")), Done(), Done());
        await chat.StreamAsync("send hello");
        chat.Answer("c1", ApprovalChoice.Approved);

        await chat.GoOnAsync(streamed);

        AuditEvent.ToolCall start = chat.Sink.Records.First();
        Assert.Multiple(() =>
        {
            Assert.That(start.Call, Is.EqualTo("c1"));
            Assert.That(start.Attribution.Authority, Is.EqualTo(AuditAuthority.OfAnswer(chat.RequestFor("c1"))));
        });
    }

    /// <summary>
    /// A later call in the same turn that reuses an approved call's id, to another tool, runs under the policy: the
    /// answer is named only on the very call it approved.
    /// </summary>
    [Test]
    public async Task ACallReusingAnApprovedCallsId_RunsUnderThePolicy()
    {
        var chat = new AskingChat(Calls(Send("c1")), Calls(Bare("c1", nameof(DeskTools.Peek))), Done());
        await chat.StreamAsync("send hello");
        chat.Answer("c1", ApprovalChoice.Approved);

        await chat.ResumeAsync();

        AuditEvent.ToolCall peek = chat.Sink.Records.First(line => line.Tool == nameof(DeskTools.Peek));
        Assert.That(peek.Attribution.Authority, Is.EqualTo(AuditAuthority.OfPolicy(nameof(DeskPolicy))));
    }

    /// <summary>
    /// An approval names only the first call it lets run: the model making that very call again, same id, tool and
    /// arguments, later in the same turn, runs under the policy.
    /// </summary>
    [Test]
    public async Task ACallRepeatingAnApprovedCall_LaterInTheTurn_RunsUnderThePolicy()
    {
        var chat = new AskingChat(Calls(Send("c1"), Bare("c2", nameof(DeskTools.Peek))),
            Calls(Bare("c2", nameof(DeskTools.Peek))), Done());
        await chat.StreamAsync("send, then peek");
        chat.Answer("c1", ApprovalChoice.Approved);
        chat.Answer("c2", ApprovalChoice.Approved);

        await chat.ResumeAsync();

        var peeks = chat.Sink.Records.Where(line => line.Tool == nameof(DeskTools.Peek))
            .Select(line => line.Attribution.Authority);
        Assert.That(peeks,
            Is.EqualTo(new[]
            {
                AuditAuthority.OfAnswer(chat.RequestFor("c2")), AuditAuthority.OfPolicy(nameof(DeskPolicy))
            }));
    }

    /// <summary>
    /// Each answer is written as the set goes on, before the model is asked and before the call it approves runs,
    /// naming what was decided, the request and the call, and keeping no arguments, which its asked line holds.
    /// </summary>
    [TestCase(ApprovalChoice.Approved, DecisionKind.Approved, true)]
    [TestCase(ApprovalChoice.Approved, DecisionKind.Approved, false)]
    [TestCase(ApprovalChoice.ApprovedForThisChat, DecisionKind.ApprovedForThisChat, true)]
    [TestCase(ApprovalChoice.ApprovedForThisChat, DecisionKind.ApprovedForThisChat, false)]
    [TestCase(ApprovalChoice.Rejected, DecisionKind.Rejected, true)]
    [TestCase(ApprovalChoice.Rejected, DecisionKind.Rejected, false)]
    public async Task EachAnswer_IsWrittenBeforeTheModelIsAskedOrItsCallRuns(ApprovalChoice choice,
        DecisionKind decided, bool streamed)
    {
        var chat = new AskingChat(Calls(Send("c1")), Done(), Done());
        await chat.StreamAsync("send hello");
        chat.Answer("c1", choice);
        int asked = chat.Model.Requests.Count;
        (int Asked, int Ran)? whenWritten = null;
        chat.Sink.OnDecision = line =>
        {
            if (line.Decided == decided) whenWritten = (chat.Model.Requests.Count, chat.Sink.Records.Count);
        };

        await chat.GoOnAsync(streamed);

        AuditEvent.Decision? line = chat.AnswerFor("c1");
        Assert.That(line, Is.Not.Null, "the answer wasn't written");
        Assert.Multiple(() =>
        {
            Assert.That(whenWritten, Is.EqualTo((asked, 0)), "written after the model was asked or the call ran");
            Assert.That((line!.Decided, line.Tool, line.Request), Is.EqualTo((decided, "Send", chat.RequestFor("c1"))));
            Assert.That((line.Arguments, line.HashKeyId),
                Is.EqualTo(((IReadOnlyList<AuditArgument>?)null, (string?)null)));
        });
    }

    /// <summary>
    /// An answer's line says who answered, as the host named them around the answer, not whom the turn that goes on is
    /// for, and when they answered, before the line was written; the person's answer is what decided it.
    /// </summary>
    [Test]
    public async Task AnAnswersLine_SaysWhoAnsweredAndWhen()
    {
        var chat = new AskingChat(Calls(Send("c1")), Done());
        await chat.StreamAsync("send hello");
        DateTimeOffset before = DateTimeOffset.UtcNow;
        using (TurnPrincipal.Use(Answerer))
            chat.Answer("c1", ApprovalChoice.Approved);
        DateTimeOffset after = DateTimeOffset.UtcNow;

        using (TurnPrincipal.Use(new TurnPrincipal(PrincipalKind.SharedKey, "ops-key")))
        using (UsageScope.Begin(host: "api", session: "s-1", turn: 2,
                   tags: new UsageTags(null, null, null, Cause: "nightly-check")))
            await chat.ResumeAsync();

        AuditEvent.Decision? line = chat.AnswerFor("c1");
        Assert.That(line, Is.Not.Null, "the answer wasn't written");
        Assert.That(line!.AnsweredAt, Is.Not.Null, "the answer's time wasn't kept");
        Assert.Multiple(() =>
        {
            Assert.That(line.Attribution.Principal, Is.EqualTo(new AuditPrincipal(PrincipalKind.Account,
                "tenant-1/user-7")));
            Assert.That(line.AnsweredAt, Is.InRange(before, after));
            Assert.That(line.At, Is.GreaterThanOrEqualTo(line.AnsweredAt!.Value));
            Assert.That(line.Attribution.Authority, Is.EqualTo(AuditAuthority.OfAnswer(chat.RequestFor("c1"))));
            Assert.That((line.Session, line.Turn, line.Attribution.Cause),
                Is.EqualTo(("s-1", (int?)2, "nightly-check")));
            Assert.That(line.Attribution.Agent, Is.EqualTo(chat.Sink.Records.First().Attribution.Agent));
        });
    }

    /// <summary>A rejected call is written as rejected, and, never run, writes no call line.</summary>
    [Test]
    public async Task ARejectedCall_IsWrittenAsRejected_AndWritesNoCallLine()
    {
        var chat = new AskingChat(Calls(Send("c1")), Done());
        await chat.StreamAsync("send hello");
        chat.Answer("c1", ApprovalChoice.Rejected);

        await chat.ResumeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(chat.AnswerFor("c1")?.Decided, Is.EqualTo(DecisionKind.Rejected));
            Assert.That(chat.Sink.Records, Is.Empty, "a rejected call wrote a call line");
            Assert.That(chat.Tools.Sent, Is.Empty);
        });
    }

    /// <summary>
    /// A set the person writes over before it is whole is written as written over, each request of it, a kept
    /// approval too, before the model reads their words, naming who wrote: nothing of it is approved or runs.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AWrittenOverSet_IsWrittenBeforeTheModelReadsTheWords(bool streamed)
    {
        var chat = new AskingChat(Calls(Send("c1"), Send("c2", "bye")), Done());
        await chat.StreamAsync("send both");
        chat.Answer("c1", ApprovalChoice.Approved);
        int asked = chat.Model.Requests.Count;
        int? askedWhenWritten = null;
        chat.Sink.OnDecision = line =>
        {
            if (line.Decided == DecisionKind.WrittenOver) askedWhenWritten ??= chat.Model.Requests.Count;
        };

        using (TurnPrincipal.Use(Answerer))
            await chat.SayAsync("wait, don't", streamed);

        var writtenOver = chat.Sink.Decisions.Where(line => line.Decided == DecisionKind.WrittenOver).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(writtenOver.Select(line => (line.Call, line.Request)),
                Is.EqualTo(new[] { ("c1", chat.RequestFor("c1")), ("c2", chat.RequestFor("c2")) }));
            Assert.That(askedWhenWritten, Is.EqualTo(asked), "written after the model read the words");
            Assert.That(writtenOver.Select(line => line.Attribution.Principal),
                Is.All.EqualTo(new AuditPrincipal(PrincipalKind.Account, "tenant-1/user-7")));
            Assert.That(writtenOver.Select(line => line.AnsweredAt), Is.All.Null);
            Assert.That(chat.Sink.Decisions.Where(line => line.Decided == DecisionKind.Approved), Is.Empty);
            Assert.That(chat.Tools.Sent, Is.Empty);
        });
    }

    /// <summary>
    /// A chat brought back from its saved history writes nothing for the answers it already holds: they went on the
    /// record when they took effect.
    /// </summary>
    [Test]
    public async Task AResumedChat_WritesNothingForTheAnswersItHolds()
    {
        var chat = new AskingChat(Calls(Send("c1")), Done(), Done());
        await chat.StreamAsync("send hello");
        chat.Answer("c1", ApprovalChoice.Approved);
        await chat.ResumeAsync();
        int written = chat.Sink.Decisions.Count;

        Conversation restored = chat.Engine.ResumeConversation(chat.Conversation.Messages[0].Text, savedTools: null,
            [.. chat.Conversation.Messages.Skip(1)]);
        await foreach (var _ in chat.Engine.StreamPromptAsync(restored, "and now?"))
        {
        }

        Assert.That(chat.Sink.Decisions.Skip(written).Select(line => line.Decided), Is.Empty);
    }

    /// <summary>
    /// An answer the record can't take stops the turn with the audit's error before the model is asked, and the call
    /// it approves never runs.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AnAnswerTheRecordCantTake_StopsTheTurn_AndItsCallNeverRuns(bool streamed)
    {
        var chat = new AskingChat(Calls(Send("c1")), Done(), Done());
        await chat.StreamAsync("send hello");
        chat.Answer("c1", ApprovalChoice.Approved);
        int asked = chat.Model.Requests.Count;
        chat.Sink.Ready = false;

        var stopped = Assert.ThrowsAsync<AuditUnavailableException>(() => chat.GoOnAsync(streamed));

        Assert.Multiple(() =>
        {
            Assert.That(stopped?.Message, Does.Contain("the audit can't take a record"));
            Assert.That(chat.Tools.Sent, Is.Empty, "the approved call ran");
            Assert.That(chat.Model.Requests, Has.Count.EqualTo(asked), "the model was asked");
        });
    }

    /// <summary>
    /// An answer the record couldn't take goes on it late with the next turn, once with the time the person answered,
    /// and the turn goes on to the model, while the call it approved, closed as cut off, never runs.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AnAnswerTheRecordCouldntTake_IsWrittenLateByTheNextTurn(bool streamed)
    {
        var chat = new AskingChat(Calls(Send("c1")), Done());
        await chat.StreamAsync("send hello");
        DateTimeOffset before = DateTimeOffset.UtcNow;
        chat.Answer("c1", ApprovalChoice.Approved);
        DateTimeOffset after = DateTimeOffset.UtcNow;
        chat.Sink.FailsDecision = DecisionKind.Approved;
        Assert.ThrowsAsync<AuditUnavailableException>(() => chat.GoOnAsync(streamed));

        chat.Sink.FailsDecision = null;
        await chat.SayAsync("and now?", streamed);

        AuditEvent.Decision? line = chat.AnswerFor("c1");
        Assert.That(line, Is.Not.Null, "the late answer wasn't written");
        Assert.Multiple(() =>
        {
            Assert.That(line!.AnsweredAt, Is.InRange(before, after), "not with the time the person answered");
            Assert.That(chat.Model.Requests, Has.Count.EqualTo(2), "the next turn didn't reach the model");
            Assert.That(chat.Tools.Sent, Is.Empty, "the approved call ran");
        });
    }

    /// <summary>
    /// A late answer's line is the turn's that wrote it, by its number and its cause, not the turn's that couldn't,
    /// while the request's asked line keeps the cause of the turn that asked.
    /// </summary>
    [Test]
    public async Task ALateAnswersLine_CarriesTheTurnThatWroteIt_AndItsAskTheAskingCause()
    {
        var askedFor = new UsageTags(null, null, null, Cause: "asked-for");
        var nextMessage = new UsageTags(null, null, null, Cause: "next-message");
        var chat = new AskingChat(Calls(Send("c1")), Done());
        using (UsageScope.Begin(host: "api", session: "s-1", turn: 1, tags: askedFor))
            await chat.StreamAsync("send hello");
        chat.Answer("c1", ApprovalChoice.Approved);
        chat.Sink.FailsDecision = DecisionKind.Approved;
        using (UsageScope.Begin(host: "api", session: "s-1", turn: 2, tags: askedFor))
            Assert.ThrowsAsync<AuditUnavailableException>(() => chat.ResumeAsync());

        chat.Sink.FailsDecision = null;
        using (UsageScope.Begin(host: "api", session: "s-1", turn: 3, tags: nextMessage))
            await chat.StreamAsync("and now?");

        AuditEvent.Decision? line = chat.AnswerFor("c1");
        Assert.That(line, Is.Not.Null, "the late answer wasn't written");
        Assert.Multiple(() =>
        {
            Assert.That((line!.Turn, line.Attribution.Cause), Is.EqualTo(((int?)3, "next-message")));
            Assert.That(chat.AskedFor("c1")?.Attribution.Cause, Is.EqualTo("asked-for"));
        });
    }

    /// <summary>
    /// An answer the record still can't take never stops a later turn: the turn goes on to the model with a warning
    /// that names the request, the call it approved never runs, and the answer waits for the turn after.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    [NonParallelizable]
    public async Task AnAnswerTheRecordStillCantTake_IsWarnedOf_AndTheTurnGoesOn(bool streamed)
    {
        var chat = new AskingChat(Calls(Send("c1")), Done(), Done());
        await chat.StreamAsync("send hello");
        chat.Answer("c1", ApprovalChoice.Approved);
        chat.Sink.FailsDecision = DecisionKind.Approved;
        Assert.ThrowsAsync<AuditUnavailableException>(() => chat.GoOnAsync(streamed));

        string logged = await LoggedAsync(() => chat.SayAsync("and now?", streamed));
        int askedWhileFailing = chat.Model.Requests.Count;
        chat.Sink.FailsDecision = null;
        await chat.SayAsync("and after?", streamed);

        Assert.Multiple(() =>
        {
            Assert.That(askedWhileFailing, Is.EqualTo(2), "the next turn didn't reach the model");
            Assert.That(logged, Does.Contain(
                $"[WARN] The answer to request {chat.RequestFor("c1")} still isn't on the audit record"));
            Assert.That(chat.AnswerFor("c1")?.Decided, Is.EqualTo(DecisionKind.Approved), "the answer didn't wait");
            Assert.That(chat.Tools.Sent, Is.Empty, "the approved call ran");
        });
    }

    /// <summary>
    /// Answers that took effect as a turn opened, in a turn that stopped before their lines were written, as a policy
    /// that fails stops it, go on the record late: one the record still can't take never stops the next turn.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AnswersWhoseTurnStoppedBeforeTheirLines_AreLate(bool streamed)
    {
        var chat = new AskingChat(Calls(Send("c1")), Done());
        await chat.StreamAsync("send hello");
        chat.Answer("c1", ApprovalChoice.Approved);
        chat.Policy.Fails = true;
        var policyDown = Assert.ThrowsAsync<InvalidOperationException>(() => chat.GoOnAsync(streamed));
        Assert.That(policyDown?.Message, Is.EqualTo("the policy is down"));

        chat.Policy.Fails = false;
        chat.Sink.FailsDecision = DecisionKind.Approved;

        Assert.DoesNotThrowAsync(() => chat.SayAsync("and now?", streamed), "the late answer stopped the turn");
        Assert.Multiple(() =>
        {
            Assert.That(chat.Model.Requests, Has.Count.EqualTo(2), "the next turn didn't reach the model");
            Assert.That(chat.Tools.Sent, Is.Empty, "the approved call ran");
        });
    }

    /// <summary>
    /// A call the policy lets run, asked about beside a gated one and approved, whose answer the record couldn't take,
    /// runs under the policy when the model calls it again with the same id: a late answer lets nothing run.
    /// </summary>
    [Test]
    public async Task ACallReusingALateAnswersId_RunsUnderThePolicy()
    {
        var chat = new AskingChat(Calls(Send("c1"), Bare("c2", nameof(DeskTools.Peek))),
            Calls(Bare("c2", nameof(DeskTools.Peek))), Done());
        await chat.StreamAsync("send, then peek");
        chat.Answer("c1", ApprovalChoice.Approved);
        chat.Answer("c2", ApprovalChoice.Approved);
        chat.Sink.FailsDecision = DecisionKind.Approved;
        Assert.ThrowsAsync<AuditUnavailableException>(() => chat.ResumeAsync());

        chat.Sink.FailsDecision = null;
        await chat.StreamAsync("go on");

        AuditEvent.ToolCall peek = chat.Sink.Records.First(line => line.Tool == nameof(DeskTools.Peek));
        Assert.That(peek.Attribution.Authority, Is.EqualTo(AuditAuthority.OfPolicy(nameof(DeskPolicy))));
    }

    /// <summary>
    /// A call the person approved that the policy refuses is written as approved, then as refused by the policy,
    /// never by the answer, and it doesn't run.
    /// </summary>
    [Test]
    public async Task AnApprovedCallThePolicyRefuses_IsRefusedByThePolicy_NotTheAnswer()
    {
        var chat = new AskingChat(Calls(Send("c1"), Bare("c2", nameof(DeskTools.Wipe))), Done());
        await chat.StreamAsync("send, then wipe");
        chat.Answer("c1", ApprovalChoice.Approved);
        chat.Answer("c2", ApprovalChoice.Approved);

        await chat.ResumeAsync();

        var lines = chat.Sink.Decisions.Where(line => line.Call == "c2").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(lines.Select(line => line.Decided),
                Is.EqualTo(new[] { DecisionKind.Asked, DecisionKind.Approved, DecisionKind.Refused }));
            Assert.That(lines[^1].Attribution.Authority, Is.EqualTo(AuditAuthority.OfPolicy(nameof(DeskPolicy))));
            Assert.That(chat.Tools.Wiped, Is.Zero);
        });
    }

    /// <summary>What the engine's log lines said on stderr while this ran.</summary>
    private static async Task<string> LoggedAsync(Func<Task> run)
    {
        TextWriter original = Console.Error;
        var stderr = new StringWriter();
        Console.SetError(stderr);
        try
        {
            AgentLogging.Configure(null);
            await run();
        }
        finally
        {
            Console.SetError(original);
        }

        return stderr.ToString();
    }
}
