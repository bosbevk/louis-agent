using LouisAgent.Composition.Messages;
using LouisAgent.Core.Agent.Messages;
using LouisAgent.Core.Agent.Messages.Holes.Approvals;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Answers;

/// <summary>
/// A chat's answers to its requests for approval, kept apart from its history until every request has one. Keeping
/// an answer runs nothing; the answers leave together, as the one message the turn that goes on sends, and only then
/// does the tool loop run the approved calls. The set is resolved whole: when the person writes before every request
/// has its answer, each request of the set is rejected, a kept approval too, and nothing from it runs.
/// </summary>
/// <remarks>
/// An answer is a request's id and yes or no, never a call: the call an approval runs is a copy of the one the chat
/// asked about, found in its own history, so an answer can't carry other arguments or a call never asked about. A kept
/// approval is only a recorded answer in a set not yet whole, never a decision that has run, so new words from the
/// person, who may be saying "wait", come before it.
/// </remarks>
internal sealed class ApprovalAnswers
{
    /// <summary>The answers kept so far, by their request's id.</summary>
    private readonly Dictionary<string, ToolApprovalResponseContent> _kept = new(StringComparer.Ordinal);

    /// <summary>Held while the kept answers are read or changed, so two answers at once never both count.</summary>
    private readonly Lock _gate = new();

    /// <summary>The calls approved for the rest of this chat, each its tool and its exact arguments.</summary>
    private readonly HashSet<CallKey> _approvedForThisChat = [];

    /// <summary>
    /// Keeps the person's answer to a request that waits, and says how many still wait; any other answer is refused
    /// and the first answer stands. An approval for this chat remembers the call too, so the same call next time is
    /// the engine's to answer.
    /// </summary>
    public ApprovalAnswerReceipt Record(IReadOnlyList<ChatMessage> history, string requestId, ApprovalChoice choice)
    {
        lock (_gate)
        {
            var pending = PendingApprovals.In(history);
            if (!pending.Readable) return new ApprovalAnswerReceipt(ApprovalAnswerStatus.UnreadableHistory, 0);
            if (!pending.Asked(requestId))
                return new ApprovalAnswerReceipt(ApprovalAnswerStatus.UnknownRequest, Outstanding(pending));
            if (_kept.ContainsKey(requestId) || pending.Answered(requestId))
                return new ApprovalAnswerReceipt(ApprovalAnswerStatus.AlreadyAnswered, Outstanding(pending));

            var request = pending.Waiting.Single(waiting => waiting.RequestId == requestId);
            _kept[requestId] = choice == ApprovalChoice.Rejected
                ? AnswerTo(request, approved: false, AgentToolMessage.ApprovalRejected)
                : AnswerTo(request, approved: true, reason: null);
            if (choice == ApprovalChoice.ApprovedForThisChat)
                _approvedForThisChat.Add(CallKey.Of((FunctionCallContent)request.ToolCall));
            return new ApprovalAnswerReceipt(ApprovalAnswerStatus.Recorded, Outstanding(pending));
        }
    }

    /// <summary>The request is for a call the person approved for the rest of this chat.</summary>
    public bool Remembers(ToolApprovalRequestContent request)
    {
        lock (_gate) return IsRemembered(request);
    }

    /// <summary>Answers as approved every waiting request for a call the person approved for this chat.</summary>
    public void AnswerRemembered(IReadOnlyList<ChatMessage> history)
    {
        lock (_gate)
        {
            var pending = PendingApprovals.In(history);
            if (!pending.Readable) return;
            var remembered = pending.Waiting
                .Where(request => !_kept.ContainsKey(request.RequestId) && IsRemembered(request)).ToList();
            foreach (var request in remembered) _kept[request.RequestId] = AnswerTo(request, true, reason: null);
        }
    }

    /// <summary>The request is for a call approved for this chat; asked under the lock.</summary>
    private bool IsRemembered(ToolApprovalRequestContent request) =>
        request.ToolCall is FunctionCallContent call && _approvedForThisChat.Contains(CallKey.Of(call));

    /// <summary>Every request that waits has its answer kept, so the set can go on.</summary>
    public bool Whole(IReadOnlyList<ChatMessage> history)
    {
        lock (_gate)
        {
            var pending = PendingApprovals.In(history);
            return pending.Readable && pending.Waiting.Count > 0 && Outstanding(pending) == 0;
        }
    }

    /// <summary>The requests that wait with no answer kept.</summary>
    public int Outstanding(IReadOnlyList<ChatMessage> history)
    {
        lock (_gate) return Outstanding(PendingApprovals.In(history));
    }

    /// <summary>
    /// What the person's new message closes, sent before it: every request that waits, answered as a rejection that
    /// says they wrote instead, with the kept answers dropped; nothing when no request waits.
    /// </summary>
    public IReadOnlyList<ChatMessage> WrittenOver(IReadOnlyList<ChatMessage> history)
    {
        lock (_gate)
        {
            var pending = PendingApprovals.In(history);
            if (!pending.Readable)
                throw new InvalidOperationException(MessageText.Format(AgentErrorMessage.ApprovalHistoryUnreadable));
            if (pending.Waiting.Count == 0) return [];

            _kept.Clear();
            var rejections = pending.Waiting
                .Select(request => AnswerTo(request, approved: false, AgentToolMessage.ApprovalNotAnswered));
            return [new ChatMessage(ChatRole.User, [.. rejections])];
        }
    }

    /// <summary>
    /// The message the turn that goes on sends: every kept answer, in the order the requests were asked. It is
    /// refused while a request still waits, when nothing is kept, or when the history can't be read.
    /// </summary>
    public ChatMessage Take(IReadOnlyList<ChatMessage> history)
    {
        lock (_gate)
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

            var answers = new ChatMessage(ChatRole.User,
                [.. pending.Waiting.Select(request => _kept[request.RequestId])]);
            _kept.Clear();
            return answers;
        }
    }

    /// <summary>The requests that wait with no answer kept.</summary>
    private int Outstanding(PendingApprovals pending) =>
        pending.Waiting.Count(request => !_kept.ContainsKey(request.RequestId));

    /// <summary>
    /// The answer to a request, on a copy of its call, with what the model is told of a rejection.
    /// </summary>
    private static ToolApprovalResponseContent AnswerTo(ToolApprovalRequestContent request, bool approved,
        AgentToolMessage? reason)
    {
        var copy = FunctionCallCopy.Of((FunctionCallContent)request.ToolCall);
        return new ToolApprovalResponseContent(request.RequestId, approved, copy)
        {
            Reason = reason is { } said ? MessageText.Format(said) : null
        };
    }
}
