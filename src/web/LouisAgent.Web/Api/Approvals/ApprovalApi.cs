using LouisAgent.Choices;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.SessionStream.Wire.Requests.Approvals;

namespace LouisAgent.Web.Api.Approvals;

/// <summary>
/// The API's two routes for the person's answers to a chat's requests for approval: one records an answer and runs
/// nothing, the other streams the turn the answers send once none waits.
/// </summary>
public sealed class ApprovalApi(AgentApi api)
{
    /// <summary>Records the answer to one request; the receipt says how many still wait. A refusal throws.</summary>
    public Task<ApprovalAnswerReceipt> AnswerAsync(string sessionId, string requestId, bool approved)
    {
        var answer = new ApprovalAnswerRequest((approved ? ApprovalChoice.Approved : ApprovalChoice.Rejected).Wire());
        return api.PostAsync<ApprovalAnswerReceipt>(
            $"v1/sessions/{sessionId}/approvals/{Uri.EscapeDataString(requestId)}", answer, SessionJson.SnakeCase);
    }

    /// <summary>
    /// The turn the answers send, streamed as a message's turn is, once every request has its answer.
    /// </summary>
    public IAsyncEnumerable<SessionEvent> GoOnAsync(string sessionId, Action? onServerPaced) =>
        api.StreamPostAsync($"v1/sessions/{sessionId}/approvals/continue", body: null, onServerPaced);
}
