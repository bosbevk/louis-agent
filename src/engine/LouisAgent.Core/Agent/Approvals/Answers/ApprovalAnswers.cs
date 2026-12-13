using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Agent.Audit.Decisions;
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

    /// <summary>
    /// The mark an answer that approves its call for this chat carries in the history, so a chat brought back from
    /// its saved history remembers it.
    /// </summary>
    public const string ForThisChatMark = "approved_for_this_chat";

    /// <summary>
    /// The mark a rejection carries in the history when the person's new message wrote its set over, so it reads
    /// back as written over rather than a no.
    /// </summary>
    public const string WrittenOverMark = "written_over";

    /// <summary>The calls approved for the rest of this chat, each its tool and its exact arguments.</summary>
    private readonly HashSet<CallKey> _approvedForThisChat = [];

    /// <summary>
    /// The kept answers, by their request's id, that approve their call for this chat once the set goes on.
    /// </summary>
    private readonly HashSet<string> _forThisChat = new(StringComparer.Ordinal);

    /// <summary>
    /// Each answer given here, held with who gave it and when until it is on the record; none of a saved history's.
    /// </summary>
    public GivenAnswers Given { get; } = new();

    /// <summary>
    /// Keeps the person's answer to a request that waits, with whom the host names now and when by that clock, and
    /// says how many still wait; any other answer is refused and the first answer stands. An approval for this chat
    /// remembers the call only once its set goes on, so a set the person's new words cancel leaves nothing standing.
    /// </summary>
    public ApprovalAnswerReceipt Record(IReadOnlyList<ChatMessage> history, string requestId, ApprovalChoice choice,
        TimeProvider clock)
    {
        lock (_gate)
        {
            var pending = PendingApprovals.In(history);
            if (!pending.Readable) return new ApprovalAnswerReceipt(ApprovalAnswerStatus.UnreadableHistory, 0);
            if (!pending.HasAsked(requestId))
                return new ApprovalAnswerReceipt(ApprovalAnswerStatus.UnknownRequest, CountOutstanding(pending));
            if (_kept.ContainsKey(requestId) || pending.HasAnswered(requestId))
                return new ApprovalAnswerReceipt(ApprovalAnswerStatus.AlreadyAnswered, CountOutstanding(pending));

            var request = pending.Waiting.Single(waiting => waiting.RequestId == requestId);
            var answer = choice == ApprovalChoice.Rejected
                ? AnswerTo(request, approved: false, AgentToolMessage.ApprovalRejected)
                : AnswerTo(request, approved: true, reason: null);
            _kept[requestId] = Given.Keep(answer, GivenAnswer.Of(request, choice, clock.GetUtcNow()));
            if (choice == ApprovalChoice.ApprovedForThisChat) _forThisChat.Add(requestId);
            return new ApprovalAnswerReceipt(ApprovalAnswerStatus.Recorded, CountOutstanding(pending));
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
    public bool IsWhole(IReadOnlyList<ChatMessage> history)
    {
        lock (_gate)
        {
            var pending = PendingApprovals.In(history);
            return pending.Readable && pending.Waiting.Count > 0 && CountOutstanding(pending) == 0;
        }
    }

    /// <summary>
    /// The id of every request the history still waits on, answered or not, in the order asked: the set a new
    /// message writes over when it isn't whole. None when the history can't be read.
    /// </summary>
    public IReadOnlyList<string> WaitingRequestIds(IReadOnlyList<ChatMessage> history)
    {
        lock (_gate)
        {
            var pending = PendingApprovals.In(history);
            return pending.Readable ? [.. pending.Waiting.Select(request => request.RequestId)] : [];
        }
    }

    /// <summary>The requests that wait with no answer kept.</summary>
    public int CountOutstanding(IReadOnlyList<ChatMessage> history)
    {
        lock (_gate) return CountOutstanding(PendingApprovals.In(history));
    }

    /// <summary>
    /// What the person's new message closes, sent before it: every request that waits, answered as a rejection that
    /// says they wrote instead, with the kept answers dropped; nothing when no request waits.
    /// </summary>
    public IReadOnlyList<ChatMessage> RejectWaiting(IReadOnlyList<ChatMessage> history)
    {
        lock (_gate)
        {
            var pending = PendingApprovals.In(history);
            if (!pending.Readable)
                throw new InvalidOperationException(MessageText.Format(AgentErrorMessage.ApprovalHistoryUnreadable));
            if (pending.Waiting.Count == 0) return [];

            _kept.Clear();
            _forThisChat.Clear();
            Given.Drop();
            // Each rejection is the person's words over it, from whom the host names now.
            var rejections = pending.Waiting.Select(request => Given.Keep(
                Marked(AnswerTo(request, approved: false, AgentToolMessage.ApprovalNotAnswered), WrittenOverMark),
                GivenAnswer.WrittenOver(request)));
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
            if (CountOutstanding(pending) is var outstanding and > 0)
            {
                var stillWaiting = new ApprovalsStillWaitingHoles(outstanding);
                throw new InvalidOperationException(
                    MessageText.Format(AgentErrorMessage.ApprovalsStillWaiting, stillWaiting));
            }

            var answers = new ChatMessage(ChatRole.User, [.. pending.Waiting.Select(Commit)]);
            _kept.Clear();
            _forThisChat.Clear();
            return answers;
        }
    }

    /// <summary>
    /// The results that close each call a chat's history approved but holds no result for, as a host stopped mid-call
    /// leaves it, so the tool loop never runs it again; none when every approved call has its result.
    /// </summary>
    public static IReadOnlyList<ChatMessage> CloseInterrupted(IReadOnlyList<ChatMessage> history)
    {
        var contents = history.SelectMany(message => message.Contents).ToList();
        var resulted = contents.OfType<FunctionResultContent>().Select(result => result.CallId)
            .ToHashSet(StringComparer.Ordinal);
        var cutOff = contents.OfType<ToolApprovalResponseContent>().Where(answer => answer.Approved)
            .Select(answer => answer.ToolCall).OfType<FunctionCallContent>()
            .Where(call => !resulted.Contains(call.CallId))
            .Select(call => new FunctionResultContent(call.CallId, InterruptedResult))
            .ToList<AIContent>();
        return cutOff.Count == 0 ? [] : [new ChatMessage(ChatRole.Tool, cutOff)];
    }

    /// <summary>What the model reads of a call cut off after its approval.</summary>
    private static string InterruptedResult => MessageText.Format(AgentToolMessage.ApprovalInterrupted);

    /// <summary>
    /// Remembers the calls the answers among these messages approved for this chat, as they join the chat's history,
    /// a saved history brought back after a restart among them; a set left half answered left no answer in the
    /// history, so it remembers nothing.
    /// </summary>
    public void RememberFrom(IReadOnlyList<ChatMessage> history)
    {
        lock (_gate)
        {
            var marked = history.SelectMany(message => message.Contents).OfType<ToolApprovalResponseContent>()
                .Where(answer => answer.Approved && IsMarked(answer, ForThisChatMark))
                .Select(answer => answer.ToolCall).OfType<FunctionCallContent>();
            foreach (var call in marked) _approvedForThisChat.Add(CallKey.Of(call));
        }
    }

    /// <summary>
    /// A kept answer as its set goes on: one that approves its call for this chat is marked so, and the chat
    /// remembers the call once the answer joins its history. Asked under the lock.
    /// </summary>
    private ToolApprovalResponseContent Commit(ToolApprovalRequestContent request)
    {
        var answer = _kept[request.RequestId];
        return _forThisChat.Contains(request.RequestId) ? Marked(answer, ForThisChatMark) : answer;
    }

    /// <summary>The answer, carrying the mark in the history.</summary>
    private static ToolApprovalResponseContent Marked(ToolApprovalResponseContent answer, string mark)
    {
        answer.AdditionalProperties ??= [];
        answer.AdditionalProperties[mark] = true;
        return answer;
    }

    /// <summary>
    /// The answer carries the mark: as written, or as read back from JSON, where the value comes back a JSON true.
    /// </summary>
    private static bool IsMarked(ToolApprovalResponseContent answer, string mark) =>
        answer.AdditionalProperties?.TryGetValue(mark, out var value) == true &&
        value is true or JsonElement { ValueKind: JsonValueKind.True };

    /// <summary>
    /// Every request the history asked, in the order asked, with where it stands: settled in the history, an answer
    /// kept while its set waits, or no answer yet.
    /// </summary>
    public ApprovalStatesReply StatesOf(IReadOnlyList<ChatMessage> history)
    {
        lock (_gate)
        {
            var contents = history.SelectMany(message => message.Contents).ToList();
            var settled = contents.OfType<ToolApprovalResponseContent>().DistinctBy(answer => answer.RequestId)
                .ToDictionary(answer => answer.RequestId, StringComparer.Ordinal);
            var states = contents.OfType<ToolApprovalRequestContent>().DistinctBy(request => request.RequestId)
                .Select(request => StateOf(request.RequestId, settled)).ToList();
            return new ApprovalStatesReply(states);
        }
    }

    /// <summary>Where one request stands; asked under the lock.</summary>
    /// <remarks>Guard clauses (ADR 0051): settled, then kept, then waiting.</remarks>
    private ApprovalRequestState StateOf(string requestId,
        IReadOnlyDictionary<string, ToolApprovalResponseContent> settled)
    {
        if (settled.TryGetValue(requestId, out var done))
            return new ApprovalRequestState(requestId, ApprovalStage.Done,
                OutcomeOf(done, IsMarked(done, ForThisChatMark)));
        if (_kept.TryGetValue(requestId, out var kept))
            return new ApprovalRequestState(requestId, ApprovalStage.Answered,
                OutcomeOf(kept, _forThisChat.Contains(requestId)));
        return new ApprovalRequestState(requestId, ApprovalStage.Waiting, Outcome: null);
    }

    /// <summary>What an answer came to.</summary>
    /// <remarks>A switch on the answer's shape (ADR 0051), one arm an outcome.</remarks>
    private static ApprovalOutcome OutcomeOf(ToolApprovalResponseContent answer, bool forThisChat) =>
        (answer.Approved, forThisChat, IsMarked(answer, WrittenOverMark)) switch
        {
            (true, true, _) => ApprovalOutcome.ApprovedForThisChat,
            (true, false, _) => ApprovalOutcome.Approved,
            (false, _, true) => ApprovalOutcome.WrittenOver,
            _ => ApprovalOutcome.Rejected
        };

    /// <summary>The requests that wait with no answer kept.</summary>
    private int CountOutstanding(PendingApprovals pending) =>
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
