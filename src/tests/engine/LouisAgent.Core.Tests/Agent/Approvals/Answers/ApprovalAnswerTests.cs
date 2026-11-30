using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.SessionStream.Wire.Requests.Approvals;

namespace LouisAgent.Core.Tests.Agent.Approvals.Answers;

/// <summary>
/// A person answers each request for approval on its own, by its id and yes or no. An answer is recorded and runs
/// nothing; the turn goes on only once every request has its answer, and then only the approved calls run, each with
/// its request's own arguments. An answer to a request that doesn't wait is refused.
/// </summary>
public class ApprovalAnswerTests
{
    /// <summary>
    /// Of two calls, the approved one runs, with its own amount, and the rejected one doesn't, whichever is answered
    /// first.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task TwoCalls_OneApprovedOneRejected_OnlyTheApprovedRuns(bool approvedFirst)
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();

        if (approvedFirst)
        {
            chat.Answer("c1", approved: true);
            chat.Answer("c2", approved: false);
        }
        else
        {
            chat.Answer("c2", approved: false);
            chat.Answer("c1", approved: true);
        }

        await chat.ResumeAsync();

        Assert.That(chat.Paid, Is.EqualTo(new[] { 5 }));
    }

    /// <summary>An answer to one of two is recorded, says one still waits, and runs nothing.</summary>
    [Test]
    public async Task AnAnswerToOneOfTwo_IsRecorded_OneStillWaits_AndNothingRuns()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();

        var receipt = chat.Answer("c1", approved: true);

        Assert.Multiple(() =>
        {
            Assert.That(receipt, Is.EqualTo(new ApprovalAnswerReceipt(ApprovalAnswerStatus.Recorded, Outstanding: 1)));
            Assert.That(chat.Paid, Is.Empty, "recording an approval ran the tool");
        });
    }

    /// <summary>The turn can't go on while a request still waits, and nothing runs.</summary>
    [Test]
    public async Task ResumingWhileARequestWaits_IsRefused_AndNothingRuns()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();
        chat.Answer("c1", approved: true);

        Assert.ThrowsAsync<InvalidOperationException>(chat.ResumeAsync);
        Assert.That(chat.Paid, Is.Empty);
    }

    /// <summary>The last request's answer leaves none waiting.</summary>
    [Test]
    public async Task TheLastAnswer_LeavesNoneWaiting()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();
        chat.Answer("c2", approved: false);

        var receipt = chat.Answer("c1", approved: true);

        Assert.That(receipt, Is.EqualTo(new ApprovalAnswerReceipt(ApprovalAnswerStatus.Recorded, Outstanding: 0)));
    }

    /// <summary>
    /// The same request answered again, before the turn goes on or after it, is refused and doesn't change the first
    /// answer, and the call runs once.
    /// </summary>
    [Test]
    public async Task ARepeatedAnswer_IsRefused_AndTheCallRunsOnce()
    {
        var chat = new PayingChat(5);
        await chat.AskAsync();
        chat.Answer("c1", approved: true);

        var changed = chat.Answer("c1", approved: false);
        await chat.ResumeAsync();
        var afterwards = chat.Answer("c1", approved: true);

        Assert.Multiple(() =>
        {
            Assert.That(changed.Status, Is.EqualTo(ApprovalAnswerStatus.AlreadyAnswered));
            Assert.That(afterwards.Status, Is.EqualTo(ApprovalAnswerStatus.AlreadyAnswered));
            Assert.That(chat.Paid, Is.EqualTo(new[] { 5 }));
            Assert.ThrowsAsync<InvalidOperationException>(chat.ResumeAsync, "a second resume with nothing recorded");
        });
    }

    /// <summary>An answer to a request the chat never made is refused, and nothing runs.</summary>
    [Test]
    public async Task AnAnswerToAnUnknownRequest_IsRefused_AndRunsNothing()
    {
        var chat = new PayingChat(5);
        await chat.AskAsync();

        var receipt = chat.Engine.AnswerApproval(chat.Conversation, "never-asked", ApprovalChoice.Approved);

        Assert.Multiple(() =>
        {
            Assert.That(receipt,
                Is.EqualTo(new ApprovalAnswerReceipt(ApprovalAnswerStatus.UnknownRequest, Outstanding: 1)));
            Assert.That(chat.Paid, Is.Empty);
        });
    }

    /// <summary>
    /// The engine says where each request stands: an answer kept while another request of its set waits is
    /// answered, the other waiting; once the set goes on, each is done with what it came to.
    /// </summary>
    [Test]
    public async Task EachRequestsState_IsWaitingAnsweredOrDone_WithWhatItCameTo()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();
        chat.Engine.AnswerApproval(chat.Conversation, chat.RequestFor("c1"), ApprovalChoice.ApprovedForThisChat);
        var halfway = chat.Engine.ApprovalStates(chat.Conversation).Approvals;
        chat.Answer("c2", approved: false);
        await chat.ResumeAsync();

        var settled = chat.Engine.ApprovalStates(chat.Conversation).Approvals;
        Assert.Multiple(() =>
        {
            Assert.That(halfway, Is.EqualTo(new[]
            {
                new ApprovalRequestState(chat.RequestFor("c1"), ApprovalStage.Answered,
                    ApprovalOutcome.ApprovedForThisChat),
                new ApprovalRequestState(chat.RequestFor("c2"), ApprovalStage.Waiting, null)
            }));
            Assert.That(settled.Select(state => (state.Stage, state.Outcome)),
                Is.EqualTo(new (ApprovalStage, ApprovalOutcome?)[]
                {
                    (ApprovalStage.Done, ApprovalOutcome.ApprovedForThisChat),
                    (ApprovalStage.Done, ApprovalOutcome.Rejected)
                }));
        });
    }

    /// <summary>A set the person's message wrote over is done, every request of it written over.</summary>
    [Test]
    public async Task ASetWrittenOver_IsDone_EveryRequestWrittenOver()
    {
        var chat = new PayingChat(5, 9);
        await chat.AskAsync();
        chat.Answer("c1", approved: true);

        await chat.SayAsync("never mind");

        var states = chat.Engine.ApprovalStates(chat.Conversation).Approvals;
        Assert.That(states.Select(state => (state.Stage, state.Outcome)),
            Is.EqualTo(new (ApprovalStage, ApprovalOutcome?)[]
            {
                (ApprovalStage.Done, ApprovalOutcome.WrittenOver),
                (ApprovalStage.Done, ApprovalOutcome.WrittenOver)
            }));
    }
}
