using LouisAgent.SessionStream;
using LouisAgent.Web.Api.Approvals;
using LouisAgent.Web.Chats.Approvals.Skills;
using LouisAgent.Web.Chats.Words;

namespace LouisAgent.Web.Chats.Approvals;

/// <summary>
/// The chat's side of what the person decides the agent may do: an answer to a request for approval is sent and shown
/// on its request, which runs nothing, and the turn that goes on is the API's to stream once none waits and the
/// runner's to play; a decision about a skill the agent made is sent and shown on the skill. A refusal, a stale button
/// among them, is said in the app's words, and what it was for still waits.
/// </summary>
public sealed class ChatApprovals(ApprovalApi approvals, ChatWords words)
{
    /// <summary>Sends the person's answer and shows it on the request; whether the turn may now go on.</summary>
    public async Task<DecisionSent> AnswerAsync(string sessionId, ApprovalAnswer answer)
    {
        try
        {
            var receipt = await approvals.AnswerAsync(sessionId, answer.Request.RequestId, answer.Choice);
            answer.Request.TakeAnswer(answer.Choice);
            return new DecisionSent(receipt.Outstanding == 0, Refusal: null);
        }
        catch (Exception ex)
        {
            return new DecisionSent(GoesOn: false, words.Describe(ex));
        }
    }

    /// <summary>Sends the person's decision about a skill and shows it on the skill; no turn goes on.</summary>
    public async Task<DecisionSent> DecideAsync(string sessionId, SkillAnswer answer)
    {
        try
        {
            await approvals.DecideAsync(sessionId, answer.Skill.Name, answer.Decision);
            answer.Skill.Decision = answer.Decision;
            return new DecisionSent(GoesOn: false, Refusal: null);
        }
        catch (Exception ex)
        {
            return new DecisionSent(GoesOn: false, words.Describe(ex));
        }
    }

    /// <summary>
    /// What the person's new message does to a set of requests not every one of which has its answer: the engine
    /// rejects the whole set, so each of its requests, an answered one too, shows it was written over.
    /// </summary>
    public static void WriteOverWaiting(Chat chat)
    {
        var cancelled = chat.Turns
            .Where(turn => turn.Approvals.Any(request => request.State == ApprovalState.Waiting))
            .SelectMany(turn => turn.Approvals);
        foreach (var request in cancelled) request.State = ApprovalState.WrittenOver;
    }

    /// <summary>The events of the turn the answers send.</summary>
    public IAsyncEnumerable<SessionEvent> GoOn(string sessionId, Action onServerPaced) =>
        approvals.GoOnAsync(sessionId, onServerPaced);
}
