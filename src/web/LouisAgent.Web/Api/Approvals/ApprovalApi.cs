using LouisAgent.Choices;
using LouisAgent.SessionStream;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.SessionStream.Wire.Requests.Skills;

namespace LouisAgent.Web.Api.Approvals;

/// <summary>
/// The API's routes for what the person decides the agent may do: one records an answer to a request for approval and
/// runs nothing, one streams the turn the answers send once none waits, and one takes a decision about a skill the
/// agent made.
/// </summary>
public sealed class ApprovalApi(AgentApi api)
{
    /// <summary>Records the answer to one request; the receipt says how many still wait. A refusal throws.</summary>
    public Task<ApprovalAnswerReceipt> AnswerAsync(string sessionId, string requestId, ApprovalChoice choice)
    {
        var answer = new ApprovalAnswerRequest(choice.Wire());
        return api.PostAsync<ApprovalAnswerReceipt>(
            $"v1/sessions/{sessionId}/approvals/{Uri.EscapeDataString(requestId)}/answer", answer,
            SessionJson.SnakeCase);
    }

    /// <summary>Every request for approval the chat asked, with where it stands, as the API holds it.</summary>
    public Task<ApprovalStatesReply> StatesAsync(string sessionId) =>
        api.GetAsync<ApprovalStatesReply>($"v1/sessions/{sessionId}/approvals", SessionJson.SnakeCase);

    /// <summary>
    /// Takes the person's decision about the version of a skill the agent made that this hash names. A refusal throws.
    /// </summary>
    public Task<SkillDecisionReceipt> DecideAsync(string sessionId, string name, SkillDecision decision,
        string? hash)
    {
        var decided = new SkillDecisionRequest(decision.Wire()) { Hash = hash };
        return api.PostAsync<SkillDecisionReceipt>(
            $"v1/sessions/{sessionId}/skills/{Uri.EscapeDataString(name)}/decide", decided, SessionJson.SnakeCase);
    }

    /// <summary>
    /// The turn the answers send, streamed as a message's turn is, once every request has its answer.
    /// </summary>
    public IAsyncEnumerable<SessionEvent> GoOnAsync(string sessionId, Action? onServerPaced) =>
        api.StreamPostAsync($"v1/sessions/{sessionId}/approvals/continue", body: null, onServerPaced);
}
