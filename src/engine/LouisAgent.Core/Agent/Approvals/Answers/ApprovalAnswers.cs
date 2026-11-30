using LouisAgent.Composition.Messages;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Approvals;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Answers;

/// <summary>
/// A chat's answers to its requests for approval, kept apart from its history until every request has one. Keeping
/// an answer runs nothing; the answers leave together, as the one message the turn that goes on sends, and only then
/// does the tool loop run the approved calls.
/// </summary>
/// <remarks>
/// An answer is a request's id and yes or no, never a call: the call an approval runs is a copy of the one the chat
/// asked about, found in its own history, so an answer can't carry other arguments or a call never asked about.
/// </remarks>
internal sealed class ApprovalAnswers
{
    /// <summary>The answers kept so far, by their request's id.</summary>
    private readonly Dictionary<string, ToolApprovalResponseContent> _kept = new(StringComparer.Ordinal);

    /// <summary>
    /// Keeps the person's answer to a request that waits, and says how many still wait; any other answer is refused
    /// and the first answer stands.
    /// </summary>
    public ApprovalAnswerReceipt Record(IReadOnlyList<ChatMessage> history, string requestId, bool approved)
    {
        var pending = PendingApprovals.In(history);
        if (!pending.Readable) return new ApprovalAnswerReceipt(ApprovalAnswerStatus.UnreadableHistory, 0);
        if (!pending.Asked(requestId))
            return new ApprovalAnswerReceipt(ApprovalAnswerStatus.UnknownRequest, Outstanding(pending));
        if (_kept.ContainsKey(requestId) || pending.Answered(requestId))
            return new ApprovalAnswerReceipt(ApprovalAnswerStatus.AlreadyAnswered, Outstanding(pending));

        var request = pending.Waiting.Single(waiting => waiting.RequestId == requestId);
        _kept[requestId] = AnswerTo(request, approved);
        return new ApprovalAnswerReceipt(ApprovalAnswerStatus.Recorded, Outstanding(pending));
    }

    /// <summary>
    /// The message the turn that goes on sends: every kept answer, in the order the requests were asked. It is
    /// refused while a request still waits, when nothing is kept, or when the history can't be read.
    /// </summary>
    public ChatMessage Take(IReadOnlyList<ChatMessage> history)
    {
        var pending = PendingApprovals.In(history);
        if (!pending.Readable)
            throw new InvalidOperationException(MessageText.Format(AgentErrorMessage.ApprovalHistoryUnreadable));
        if (pending.Waiting.Count == 0 || _kept.Count == 0)
            throw new InvalidOperationException(MessageText.Format(AgentErrorMessage.NoApprovalAnswers));
        if (Outstanding(pending) is var outstanding and > 0)
        {
            var stillWaiting = new ApprovalsStillWaitingHoles(outstanding);
            throw new InvalidOperationException(
                MessageText.Format(AgentErrorMessage.ApprovalsStillWaiting, stillWaiting));
        }

        var answers = new ChatMessage(ChatRole.User, [.. pending.Waiting.Select(request => _kept[request.RequestId])]);
        _kept.Clear();
        return answers;
    }

    /// <summary>The requests that wait with no answer kept.</summary>
    private int Outstanding(PendingApprovals pending) =>
        pending.Waiting.Count(request => !_kept.ContainsKey(request.RequestId));

    /// <summary>
    /// The answer to a request, on a copy of its call; a rejection tells the model the person said no.
    /// </summary>
    private static ToolApprovalResponseContent AnswerTo(ToolApprovalRequestContent request, bool approved)
    {
        var copy = FunctionCallCopy.Of((FunctionCallContent)request.ToolCall);
        return new ToolApprovalResponseContent(request.RequestId, approved, copy)
        {
            Reason = approved ? null : MessageText.Format(AgentToolMessage.ApprovalRejected)
        };
    }
}
