using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Approvals;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Log;
using LouisAgent.Choices;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Replies.Approvals;
using LouisAgent.SessionStream.Wire.Replies.Skills;
using LouisAgent.SessionStream.Wire.Requests.Approvals;
using LouisAgent.SessionStream.Wire.Requests.Skills;
using Microsoft.AspNetCore.Http.HttpResults;
using AnswerAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<
        LouisAgent.SessionStream.Wire.Replies.Approvals.ApprovalAnswerReceipt>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using DecisionAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<
        LouisAgent.SessionStream.Wire.Replies.Skills.SkillDecisionReceipt>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using StatesAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<
        LouisAgent.SessionStream.Wire.Replies.Approvals.ApprovalStatesReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using TurnAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.ServerSentEventsResult<string>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.Api.Endpoints.Sessions;

/// <summary>
/// What the person decides about what the agent may do. Their answers to a chat's requests for approval come in two
/// routes, as the engine keeps them apart: one records an answer to one request and runs nothing, saying how many
/// still wait; the other goes on once none waits, streaming the turn as a message's is. A third takes their decision
/// about a skill the agent made, the same operation the typed /approve and /reject call. A retried answer or decision
/// is refused and changes nothing, each is taken only while no turn runs, and a visitor's chat decides nothing.
/// </summary>
/// <remarks>
/// Recording an answer is not running a call, so the route that records never resumes the model, and the route that
/// goes on takes no decision. All three sit under the session's address, so whoever may send it a message may decide,
/// but for a visitor, who never decides what the owner's agent may do.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0051-flat-conditionals-and-named-endpoints.md">ADR 0051: flat conditionals and named endpoints</seealso>
internal sealed class ApprovalHandlers(AgentHostContext host)
{
    /// <summary>A line per turn beside the ledger, for the admin's overview; none when the ledger is off.</summary>
    private readonly TurnLog _turns = new(host.Agent.UsageLedger ? host.Agent.LogDirectory : null);

    /// <summary>
    /// Every request for approval the chat asked, each with where it stands and what it came to, the engine's truth a
    /// client's cards show: 404 for an unknown session, 503 for one that can't open now, 409 while a turn runs.
    /// </summary>
    public async Task<StatesAnswer> States(string id, AgentSessions sessions, HttpContext http)
    {
        var found = await sessions.GetAsync(id, SessionCaller.Of(http));
        if (found.Session is not { } session) return SessionErrors.For(found, id);
        // Read under the turn's lock, so a snapshot never shows a turn halfway through changing it.
        if (!session.TryWhileIdle(() => session.Engine.ApprovalStates(session.Conversation), out var states))
            return SessionHandlers.RefuseBusy(session);
        return TypedResults.Json(states, SessionJson.SnakeCase);
    }

    /// <summary>
    /// Records the person's answer to one request: 404 for an unknown session or a request the chat never made, 503
    /// for a session that can't open now, 403 for a visitor's chat, 400 for a body that says neither yes nor no, 409
    /// while a turn runs, for a request that has its answer already, or for a yes for the chat on a call asked about
    /// every time.
    /// </summary>
    public async Task<AnswerAnswer> Answer(string id, string requestId, ApprovalAnswerRequest request,
        AgentSessions sessions, HttpContext http)
    {
        var found = await sessions.GetAsync(id, SessionCaller.Of(http));
        if (found.Session is not { } session) return SessionErrors.For(found, id);
        if (session.FromAVisitor) return RefuseVisitor();
        // The answer is parsed once, where it enters, by its wire name.
        if (!SettingChoice.TryParse(request.Answer, out ApprovalChoice? named) || named is not { } choice)
            return ApiErrors.BadRequest(MessageText.Format(ApiApprovalText.ApprovalAnswerMissing));
        // The answer is this request's caller's, as the key gate let them in, whoever asked.
        var answerer = SessionCaller.PrincipalOf(http);
        // Held under the turn's lock, so an answer never meets a turn halfway, and two answers take turns.
        if (!session.TryWhileIdle(() => AnswerFor(session, requestId, choice, answerer), out var receipt))
            return SessionHandlers.RefuseBusy(session);

        return receipt.Status switch
        {
            ApprovalAnswerStatus.Recorded => TypedResults.Json(receipt, SessionJson.SnakeCase),
            ApprovalAnswerStatus.UnknownRequest => RefuseUnknownRequest(requestId),
            ApprovalAnswerStatus.AlreadyAnswered => RefuseAnsweredAlready(requestId),
            ApprovalAnswerStatus.NotOffered => RefuseNotOffered(requestId),
            _ => ApiErrors.Conflict(MessageText.Format(ApiApprovalText.ApprovalHistoryUnreadable))
        };
    }

    /// <summary>
    /// The person's answer to one request, given for whom the request that brought it is, as its key gate named them,
    /// so its line on the record names who answered; none names no one.
    /// </summary>
    private static ApprovalAnswerReceipt AnswerFor(AgentSession session, string requestId, ApprovalChoice choice,
        TurnPrincipal? principal)
    {
        using var answerer = TurnPrincipal.Use(principal);
        return session.Engine.AnswerApproval(session.Conversation, requestId, choice);
    }

    /// <summary>
    /// Goes on with the chat once every request has its answer, streaming the turn as a message's is: 404 for an
    /// unknown session, 503 for one that can't open now, 403 for a visitor's chat, 409 while a turn runs, while a
    /// request waits, or when none does.
    /// </summary>
    public async Task<TurnAnswer> GoOn(string id, AgentSessions sessions, OpenDoor door, HttpContext http)
    {
        var found = await sessions.GetAsync(id, SessionCaller.Of(http));
        if (found.Session is not { } session) return SessionErrors.For(found, id);
        if (session.FromAVisitor) return RefuseVisitor();
        if (!session.TryStartTurn(http.RequestAborted, out var turn)) return SessionHandlers.RefuseBusy(session);
        // The stream ends the turn; one that breaks before it streams ends with the request.
        http.Response.RegisterForDispose(new HeldTurn(session, turn));
        // Asked while the turn's lock is held, so two requests to go on can't both find the answers whole.
        if (!session.Conversation.ApprovalsAnswered)
        {
            int outstanding = session.Conversation.ApprovalsOutstanding;
            session.GiveBackTurn(turn);
            return RefuseNotWhole(outstanding);
        }

        // As a message's turn: the words paced by the engine said before the first, the site's budgets asked before
        // each model request, under the chat's tags for this turn, a visitor's day worked out now.
        if (host.Agent.StreamPace) http.Response.Headers[ApiHeaders.StreamPaced] = ApiHeaders.StreamPacedOn;
        var budgets = http.RequestServices.GetService<IBudgetCheck>();
        var turnTags = door.TagsForTurn(session.Id, session.Tags) with { Cause = session.Cause };
        var save = sessions.TurnSaveFor(session);
        // The calls the answers let run are for whom this request is, whoever asked or answered.
        return TypedResults.ServerSentEvents(TurnStream.StreamAnswersAsync(session.Engine, session, turn, _turns, save,
            budgets, turnTags, SessionCaller.PrincipalOf(http)));
    }

    /// <summary>
    /// Takes the person's decision about the version of a skill the agent made that its hash names: 404 for an unknown
    /// session or a name no draft has, 503 for a session that can't open now, 403 for a visitor's chat, 400 for a body
    /// with no decision, or an approval or a keep with no hash, 409 while a turn runs, for keeping another chat's draft
    /// for this one, or for a version that isn't the one waiting.
    /// </summary>
    public async Task<DecisionAnswer> Decide(string id, string name, SkillDecisionRequest request,
        AgentSessions sessions, HttpContext http)
    {
        var found = await sessions.GetAsync(id, SessionCaller.Of(http));
        if (found.Session is not { } session) return SessionErrors.For(found, id);
        if (session.FromAVisitor) return RefuseVisitor();
        // The decision is parsed once, where it enters, by its wire name.
        if (!SettingChoice.TryParse(request.Decision, out SkillDecision? named) || named is not { } decision)
            return ApiErrors.BadRequest(MessageText.Format(ApiApprovalText.SkillDecisionMissing));
        if (HashMissing(request, decision))
            return ApiErrors.BadRequest(MessageText.Format(ApiApprovalText.SkillHashMissing));
        // Held under the turn's lock, as an answer is, so a decision never meets a turn halfway.
        var receipt = await session.WhileIdleAsync(() =>
            session.Engine.DecideSkillAsync(session.Conversation, name, decision, request.Hash, http.RequestAborted));
        if (receipt is null) return SessionHandlers.RefuseBusy(session);

        return receipt.Status switch
        {
            SkillDecisionStatus.Decided => TypedResults.Json(receipt, SessionJson.SnakeCase),
            SkillDecisionStatus.NoDraft => ApiErrors.NotFound(receipt.Reply),
            _ => ApiErrors.Conflict(receipt.Reply)
        };
    }

    /// <summary>
    /// An approval or a keep that names no version, or too little of one to tell: it would bind to nothing the person
    /// read. A rejection needs none, since dropping a draft keeps nothing unread.
    /// </summary>
    private static bool HashMissing(SkillDecisionRequest request, SkillDecision decision) =>
        decision != SkillDecision.Rejected && request.Hash is not { Length: >= ShortHash.Length };

    /// <summary>The 403 for a visitor's chat, which never decides what the owner's agent may do.</summary>
    private static JsonHttpResult<ApiError> RefuseVisitor() =>
        ApiErrors.Forbidden(MessageText.Format(ApiApprovalText.VisitorMayNotDecide));

    /// <summary>The 404 for a request the chat never made.</summary>
    private static JsonHttpResult<ApiError> RefuseUnknownRequest(string requestId)
    {
        var unknown = new ApprovalRequestUnknownHoles(requestId);
        return ApiErrors.NotFound(MessageText.Format(ApiApprovalText.ApprovalRequestUnknown, unknown));
    }

    /// <summary>The 409 for a request that has its answer already; the first one stands.</summary>
    private static JsonHttpResult<ApiError> RefuseAnsweredAlready(string requestId)
    {
        var answered = new ApprovalAlreadyAnsweredHoles(requestId);
        return ApiErrors.Conflict(MessageText.Format(ApiApprovalText.ApprovalAlreadyAnswered, answered));
    }

    /// <summary>The 409 for an answer the request's call doesn't take, naming the ones it does.</summary>
    private static JsonHttpResult<ApiError> RefuseNotOffered(string requestId)
    {
        var notOffered = new ApprovalAnswerNotOfferedHoles(requestId);
        return ApiErrors.Conflict(MessageText.Format(ApiApprovalText.ApprovalAnswerNotOffered, notOffered));
    }

    /// <summary>The 409 for a chat asked to go on while a request waits, or with none to answer.</summary>
    private static JsonHttpResult<ApiError> RefuseNotWhole(int outstanding)
    {
        if (outstanding == 0) return ApiErrors.Conflict(MessageText.Format(ApiApprovalText.NoApprovalsToGoOn));
        var waiting = new ApprovalsOutstandingHoles(outstanding);
        return ApiErrors.Conflict(MessageText.Format(ApiApprovalText.ApprovalsOutstanding, waiting));
    }
}
