using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals.Questions;
using LouisAgent.Core.Agent.Audit.Decisions;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Approvals.Answers.Remembered;

/// <summary>
/// The calls a person approved for the rest of a chat, each its tool and its exact arguments, with the request they
/// first approved it in and whom the host named around that answer, so the engine's answer to it again keeps that first
/// authority. It holds no lock of its own: the chat's answers hold theirs around it.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed class ApprovedForThisChat
{
    /// <summary>The calls approved for the rest of this chat, each with the first approval of it.</summary>
    private readonly Dictionary<CallKey, FirstApproval> _calls = [];

    /// <summary>
    /// The request is for a call the person approved for the rest of this chat, and isn't one asked about every time.
    /// </summary>
    public bool Remembers(ToolApprovalRequestContent request) =>
        !AskedEachTime.On(request) && // An approval from before the policy asked every time no longer counts.
        request.ToolCall is FunctionCallContent call && _calls.ContainsKey(CallKey.Of(call));

    /// <summary>
    /// The engine's answer to a request for a call approved for this chat, standing on the first approval of it.
    /// </summary>
    public GivenAnswer AnswerTo(ToolApprovalRequestContent request)
    {
        FirstApproval first = _calls[CallKey.Of((FunctionCallContent)request.ToolCall)];
        return GivenAnswer.Remembered(request, first.Request, first.By);
    }

    /// <summary>
    /// Remembers the calls the answers among these messages approved for this chat, each by the first answer that did,
    /// with whom the host named around an answer given here; a saved history's answers say no one. A set left half
    /// answered left no answer in the history, so it remembers nothing.
    /// </summary>
    public void RememberFrom(IReadOnlyList<ChatMessage> history, GivenAnswers given)
    {
        var marked = history.SelectMany(message => message.Contents).OfType<ToolApprovalResponseContent>()
            .Where(answer => answer.Approved && ApprovalAnswers.ForThisChatMark.IsOn(answer));
        foreach (var answer in marked)
        {
            if (answer.ToolCall is not FunctionCallContent call) continue;
            _calls.TryAdd(CallKey.Of(call), new FirstApproval(answer.RequestId, given.WhoGave(answer)));
        }
    }

    /// <summary>The first approval of a call for this chat: the request it answered, and whom the host named.</summary>
    /// <param name="Request">The id of the request the person first approved the call in.</param>
    /// <param name="By">
    /// Whom the host named around that answer; none when it named no one, or that can't be known.
    /// </param>
    private sealed record FirstApproval(string Request, TurnPrincipal? By);
}
