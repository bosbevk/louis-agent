using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Approvals;
using LouisAgent.Api.Messages.Holes.Sessions;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Log;
using LouisAgent.Composition.Messages;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using AnswerAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<
        LouisAgent.SessionStream.Wire.Replies.Approvals.ApprovalAnswerReceipt>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using TurnAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.ServerSentEventsResult<string>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.Api.Endpoints.Sessions;

/// <summary>
/// The person's answers to a chat's requests for approval, in two routes as the engine keeps them apart: one records
/// an answer to one request and runs nothing, saying how many still wait; the other goes on once none waits,
/// streaming the turn as a message's is. A retried answer is refused and changes nothing; an answer is recorded only
/// while no turn runs, and the chat goes on once, however many ask at the same time.
/// </summary>
/// <remarks>
/// Recording an answer is not running a call, so the route that records never resumes the model, and the route that
/// goes on takes no decision. Both sit under the session's address, so whoever may send it a message may answer it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0051-flat-conditionals-and-named-endpoints.md">ADR 0051: flat conditionals and named endpoints</seealso>
internal sealed class ApprovalHandlers(AgentHostContext host)
{
    /// <summary>A line per turn beside the ledger, for the admin's overview; none when the ledger is off.</summary>
    private readonly TurnLog _turns = new(host.Agent.UsageLedger ? host.Agent.LogDirectory : null);

    /// <summary>
    /// Records the person's answer to one request: 404 for an unknown session or a request the chat never made, 400
    /// for a body that says neither yes nor no, 409 while a turn runs or for a request that has its answer already.
    /// </summary>
    public async Task<AnswerAnswer> Answer(string id, string requestId, ApprovalAnswerRequest request,
        AgentSessions sessions)
    {
        if (await sessions.GetAsync(id) is not { } session) return RefuseUnknownSession(id);
        if (request.Approved is not { } approved)
            return ApiErrors.BadRequest(MessageText.Format(ApiUserText.ApprovalAnswerMissing));
        // Held under the turn's lock, so an answer never meets a turn halfway, and two answers take turns.
        if (!session.TryWhileIdle(() => session.Engine.AnswerApproval(session.Conversation, requestId, approved),
                out var receipt))
            return SessionHandlers.RefuseBusy(session);

        return receipt.Status switch
        {
            ApprovalAnswerStatus.Recorded => TypedResults.Json(receipt, SessionJson.SnakeCase),
            ApprovalAnswerStatus.UnknownRequest => RefuseUnknownRequest(requestId),
            ApprovalAnswerStatus.AlreadyAnswered => RefuseAnsweredAlready(requestId),
            _ => ApiErrors.Conflict(MessageText.Format(ApiUserText.ApprovalHistoryUnreadable))
        };
    }

    /// <summary>
    /// Goes on with the chat once every request has its answer, streaming the turn as a message's is: 404 for an
    /// unknown session, 409 while a turn runs, while a request waits, or when none does.
    /// </summary>
    public async Task<TurnAnswer> GoOn(string id, AgentSessions sessions, OpenDoor door, HttpContext http)
    {
        if (await sessions.GetAsync(id) is not { } session) return RefuseUnknownSession(id);
        if (!session.TryStartTurn(http.RequestAborted, out var turn)) return SessionHandlers.RefuseBusy(session);
        // Asked while the turn's lock is held, so two requests to go on can't both find the answers whole.
        if (!session.Conversation.ApprovalsAnswered)
        {
            int outstanding = session.Conversation.ApprovalsOutstanding;
            session.EndTurn(turn);
            return RefuseNotWhole(outstanding);
        }

        // As a message's turn: the words paced by the engine said before the first, the site's budgets asked before
        // each model request, under the chat's tags for this turn, a visitor's day worked out now.
        if (host.Agent.StreamPace) http.Response.Headers[ApiHeaders.StreamPaced] = ApiHeaders.StreamPacedOn;
        var budgets = http.RequestServices.GetService<IBudgetCheck>();
        var turnTags = door.TagsForTurn(session.Id, session.Tags);
        var save = sessions.TurnSaveFor(session);
        return TypedResults.ServerSentEvents(TurnStream.StreamAnswersAsync(session.Engine, session, turn, _turns, save,
            budgets, turnTags));
    }

    /// <summary>The 404 for a session this instance doesn't have.</summary>
    private static JsonHttpResult<ApiError> RefuseUnknownSession(string id)
    {
        var unknown = new UnknownSessionHoles(id);
        return ApiErrors.NotFound(MessageText.Format(ApiUserText.UnknownSession, unknown));
    }

    /// <summary>The 404 for a request the chat never made.</summary>
    private static JsonHttpResult<ApiError> RefuseUnknownRequest(string requestId)
    {
        var unknown = new ApprovalRequestUnknownHoles(requestId);
        return ApiErrors.NotFound(MessageText.Format(ApiUserText.ApprovalRequestUnknown, unknown));
    }

    /// <summary>The 409 for a request that has its answer already; the first one stands.</summary>
    private static JsonHttpResult<ApiError> RefuseAnsweredAlready(string requestId)
    {
        var answered = new ApprovalAlreadyAnsweredHoles(requestId);
        return ApiErrors.Conflict(MessageText.Format(ApiUserText.ApprovalAlreadyAnswered, answered));
    }

    /// <summary>The 409 for a chat asked to go on while a request waits, or with none to answer.</summary>
    private static JsonHttpResult<ApiError> RefuseNotWhole(int outstanding)
    {
        if (outstanding == 0) return ApiErrors.Conflict(MessageText.Format(ApiUserText.NoApprovalsToGoOn));
        var waiting = new ApprovalsOutstandingHoles(outstanding);
        return ApiErrors.Conflict(MessageText.Format(ApiUserText.ApprovalsOutstanding, waiting));
    }
}
