using LouisAgent.Abstractions.Messages;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Messages;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Tests.Agent.Approvals.Answers;

/// <summary>
/// A set of requests for approval is resolved whole. When the person writes while any request of it has no answer,
/// every request of the set is rejected, a kept approval too, the model is told the person wrote instead of answering,
/// and nothing from the set runs. When every request already has its answer, the set goes on as usual, and the new
/// message is the turn after it.
/// </summary>
public class NewMessageWhileWaitingTests
{
    /// <summary>What the model is told for each call of a set the person wrote over.</summary>
    private static string WroteInstead => MessageText.Format(AgentToolMessage.ApprovalNotAnswered);

    /// <summary>
    /// With one of two approved, or one of two rejected, a new message rejects both, and neither runs.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task OneOfTwoAnswered_ThenANewMessage_RejectsBoth(bool approved)
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();
        chat.Answer("c1", approved);

        await chat.SayAsync("actually, don't make any payments");

        Assert.Multiple(() =>
        {
            Assert.That(chat.Paid, Is.Empty);
            Assert.That(chat.ResultSentFor("c1"), Does.Contain(WroteInstead));
            Assert.That(chat.ResultSentFor("c2"), Does.Contain(WroteInstead));
        });
    }

    /// <summary>Two approvals kept and a third request unanswered: a new message rejects all three.</summary>
    [Test]
    public async Task SeveralApprovalsKept_ThenANewMessage_RejectsThemAll()
    {
        var chat = new PayingChat(5, 9, 13);
        await chat.AskAsync();
        chat.Answer("c1", approved: true);
        chat.Answer("c3", approved: true);

        await chat.SayAsync("stop");

        Assert.Multiple(() =>
        {
            Assert.That(chat.Paid, Is.Empty);
            Assert.That(new[] { "c1", "c2", "c3" }.Select(chat.ResultSentFor),
                Has.All.Contains(WroteInstead));
        });
    }

    /// <summary>
    /// A new message before any answer rejects every request, the model reads a result for each call, and an answer
    /// that comes after it is refused.
    /// </summary>
    [Test]
    public async Task ANewMessageBeforeAnyAnswer_RejectsEveryRequest()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();

        await chat.SayAsync("never mind");
        var late = chat.Answer("c1", approved: true);

        Assert.Multiple(() =>
        {
            Assert.That(chat.Paid, Is.Empty);
            Assert.That(chat.ResultSentFor("c1"), Does.Contain(WroteInstead));
            Assert.That(chat.ResultSentFor("c2"), Does.Contain(WroteInstead));
            Assert.That(late.Status, Is.EqualTo(ApprovalAnswerStatus.AlreadyAnswered));
        });
    }

    /// <summary>
    /// With every request answered, a new message lets the set go on as usual, the approved call running and the
    /// rejected one not, and the message is the turn after it, the last one the model is sent.
    /// </summary>
    [Test]
    public async Task EveryRequestAnswered_ThenANewMessage_TheSetGoesOnAndTheMessageFollows()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();
        chat.Answer("c1", approved: true);
        chat.Answer("c2", approved: false);

        await chat.SayAsync("thanks");

        var lastSent = chat.Model.Requests[^1].Messages[^1];
        var beforeIt = chat.Model.Requests[^2].Messages;
        Assert.Multiple(() =>
        {
            Assert.That(chat.Paid, Is.EqualTo(new[] { 5 }));
            Assert.That(lastSent.Text, Does.EndWith("thanks"));
            Assert.That(beforeIt.Select(message => message.Text), Has.None.EndsWith("thanks"),
                "the message went with the set's turn, not after it");
        });
    }

    /// <summary>
    /// A new message over an incomplete set names every request of it the engine writes over, an answered one too,
    /// before anything else of the turn, so a host can show it the moment it happens.
    /// </summary>
    [Test]
    public async Task ANewMessageOverAnIncompleteSet_NamesEveryRequestItWritesOver_First()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();
        chat.Answer("c1", approved: true);

        var updates = await chat.SayAsync("never mind");

        var named = updates.First().Contents.OfType<ApprovalsWrittenOverContent>().Single().RequestIds;
        Assert.That(named, Is.EqualTo(new[] { chat.RequestFor("c1"), chat.RequestFor("c2") }));
    }

    /// <summary>
    /// The written-over update says what has happened, not what will: a client that reads it and goes, the stream
    /// dropped at once, still leaves the engine holding the set as written over.
    /// </summary>
    [Test]
    public async Task TheWrittenOverUpdate_ComesAfterTheSetIsWrittenOver()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();
        chat.Answer("c1", approved: true);

        await using (var turn = chat.Engine.StreamPromptAsync(chat.Conversation, "never mind").GetAsyncEnumerator())
            await turn.MoveNextAsync();

        var states = chat.Engine.ApprovalStates(chat.Conversation).Approvals;
        Assert.That(states.Select(state => (state.Stage, state.Outcome)),
            Is.EqualTo(new (ApprovalStage, ApprovalOutcome?)[]
            {
                (ApprovalStage.Done, ApprovalOutcome.WrittenOver),
                (ApprovalStage.Done, ApprovalOutcome.WrittenOver)
            }));
    }

    /// <summary>A new message over a whole set sends it on, and writes nothing over.</summary>
    [Test]
    public async Task ANewMessageOverAWholeSet_WritesNothingOver()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();
        chat.Answer("c1", approved: true);
        chat.Answer("c2", approved: false);

        var updates = await chat.SayAsync("thanks");

        Assert.That(updates.SelectMany(update => update.Contents).OfType<ApprovalsWrittenOverContent>(), Is.Empty);
    }

    /// <summary>
    /// The turn that closes an incomplete set, cancelled, runs nothing, and the chat goes on with nothing from the set
    /// run.
    /// </summary>
    [Test]
    public async Task TheClosingTurnCancelled_RunsNothing()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();
        chat.Answer("c1", approved: true);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        try
        {
            await chat.SayAsync("wait", cancelled.Token);
        }
        catch (OperationCanceledException)
        {
            // A cancelled turn may stop here; what matters is that nothing from the set runs, now or after.
        }

        await chat.SayAsync("go on");

        Assert.That(chat.Paid, Is.Empty);
    }

    /// <summary>Rejecting the set leaves every earlier message as it was.</summary>
    [Test]
    public async Task RejectingTheSet_LeavesEveryEarlierMessageAsItWas()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();
        chat.Answer("c1", approved: true);
        var before = chat.Conversation.Messages.ToList();
        var calls = before.SelectMany(message => message.Contents).OfType<ToolApprovalRequestContent>()
            .Select(request => (FunctionCallContent)request.ToolCall).ToList();

        await chat.SayAsync("never mind");

        Assert.Multiple(() =>
        {
            Assert.That(chat.Conversation.Messages.Take(before.Count),
                Is.EqualTo(before).Using<ChatMessage>(ReferenceEquals));
            Assert.That(calls.Select(call => call.InformationalOnly), Has.All.False);
        });
    }
}
