using LouisAgent.SessionStream;
using LouisAgent.Web.Api.Approvals;

namespace LouisAgent.Web.Chats.Approvals;

/// <summary>
/// The chat's side of its requests for approval: an answer is sent and shown on its request, which runs nothing; the
/// turn that goes on is the API's to stream once none waits, and the runner's to play.
/// </summary>
public sealed class ChatApprovals(ApprovalApi approvals)
{
    /// <summary>
    /// Sends the person's answer and shows it on the request; whether every request now has its answer, so the turn
    /// may go on. A refused answer throws, and the request still waits.
    /// </summary>
    public async Task<bool> AnswerAsync(string sessionId, ApprovalAnswer answer)
    {
        var receipt = await approvals.AnswerAsync(sessionId, answer.Request.RequestId, answer.Approved);
        answer.Request.Approved = answer.Approved;
        return receipt.Outstanding == 0;
    }

    /// <summary>The events of the turn the answers send.</summary>
    public IAsyncEnumerable<SessionEvent> GoOn(string sessionId, Action onServerPaced) =>
        approvals.GoOnAsync(sessionId, onServerPaced);
}
