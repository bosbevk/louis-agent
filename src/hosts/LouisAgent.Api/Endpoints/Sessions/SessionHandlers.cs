using LouisAgent.Api.Sessions.Owners;
using System.Security.Claims;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Logging.Content;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Core.Logging;
using LouisAgent.Api.Contracts;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.Api.Endpoints.Answers;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Places;
using LouisAgent.Api.Messages.Holes.Sessions;
using LouisAgent.Api.Messages.Holes.Turns;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Log;
using LouisAgent.Api.Sessions.Requests;
using LouisAgent.Api.Sessions.Streaming;
using LouisAgent.Api.Sessions.Work;
using LouisAgent.SessionStream.Wire.Replies.Work;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Usage.Budgets;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Http.HttpResults;
using CreatedAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    LouisAgent.Api.Endpoints.Answers.CreatedJson<LouisAgent.SessionStream.Wire.Replies.SessionCreatedReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using SessionAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.SessionStream.Wire.Replies.SessionReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using DeletedAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.SessionStream.Wire.Replies.SessionDeletedReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using CancelledAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.SessionStream.Wire.Replies.SessionCancelledReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using WorkAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.SessionStream.Wire.Replies.Work.SessionWorkReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using TurnAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.ServerSentEventsResult<string>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.Api.Endpoints.Sessions;

/// <summary>
/// A chat's sessions as named methods: opened with the toolsets, role and pair they keep, read, cancelled,
/// deleted, and each message answered as a stream of events in the session's format, within the API's limits.
/// </summary>
/// <remarks>
/// Introduce Parameter Object (Fowler), with the object owning the behaviour: the routes share the host the agent was
/// built as, its default web replay (parsed once, at start-up, so a bad value stops the API) and the API's limits, so
/// they live here and each route is a named method. Each returns <c>TypedResults</c> with its answers
/// declared; the replies are written with <c>SessionJson.SnakeCase</c>, the sessions API's JSON, and opening a
/// session answers <c>CreatedJson</c>.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
/// <param name="host">The host the agent was built as.</param>
/// <param name="limits">The API's limits: a tag's length, an attachment's and a page's.</param>
internal sealed partial class SessionHandlers(AgentHostContext host, ApiLimits limits)
{
    // A line per turn beside the ledger, for the admin's overview; none when the ledger is off.
    private readonly TurnLog _turns = new(host.Agent.UsageLedger ? host.Agent.LogDirectory : null);

    /// <summary>The API's log, for who opened which session.</summary>
    private static readonly ILogger Log = AgentLogging.LoggerFactory.CreateLogger("LouisAgent.Api.Sessions");

    private readonly SessionCreateOperations<CreatedAnswer> _operations = new(limits.IdleChat, TimeProvider.System,
        () => Log.Log(LogLevel.Warning, ApiLogMessage.PeerOperationCleanupFailed, tag: "API"));

    /// <summary>Validates the request and opens its session.</summary>
    private async Task<CreatedAnswer> CreateSessionCore(CreateSessionRequest? request, AgentSessions sessions,
        ClaimsPrincipal principal, HttpContext context, OpenDoor door, AgentEngineFactory engines,
        CancellationToken cancellationToken = default)
    {
        // A visitor the door admitted gets the open identity it admitted, and that identity's own toolsets,
        // whatever the body asked.
        string? admitted = OpenDoor.AdmittedIdentity(context);
        bool operatorsRun = OpenDoor.IsOperatorsRun(context);
        // The chat it is asked for from, as the caller named it: a visitor's body is narrowed below, its parent too.
        string? parent = request?.Parent;
        var caller = SessionCaller.Of(context);
        // The pair is read before the narrowing drops it, so a visitor who names another is told no, never moved.
        if (!request.TryReadPair(out var pair, out string? unreadable)) return RefuseBadRequest(unreadable!);
        if (ModelGate.CheckAtTheDoor(pair, engines.Pairs, admitted is not null, operatorsRun, caller.Keyed) is { } shut)
            return RefuseBadRequest(shut);
        if (admitted is not null) request = NarrowToTheOpenIdentity(request, admitted, engines, operatorsRun);
        if (request?.InvalidTag(limits) is { } invalid)
        {
            var tooLong = new InvalidTagHoles(invalid, limits.TagLength);
            return RefuseBadRequest(MessageText.Format(ApiUserText.InvalidTag, tooLong));
        }

        if (!string.IsNullOrWhiteSpace(request?.TimeZone) && UserPlace.FindTimeZone(request.TimeZone) is null)
        {
            var unknownZone = new UnknownTimeZoneHoles(request.TimeZone);
            return RefuseBadRequest(MessageText.Format(ApiUserText.UnknownTimeZone, unknownZone));
        }

        // "stream" names the format the session's events are written in.
        if (ReadFormat(request) is not { } format) return RefuseUnknownFormat(request!.Stream);
        if (!ReplayResolution.TryResolve(request, host.Agent.WebReplay, host.Agent.KeepsRecordings, out var replay,
                out string? refusal))
            return RefuseBadRequest(refusal!);

        // Who opened it, when a signed-in person did: read from the cookie's claims, never from the body.
        var opener = SessionOpener.Of(principal);
        // A visitor's session carries their day's tag, made here from the address the door counted, never
        // asked of the body, so nobody can name another visitor's.
        var tags = request is null
            ? null
            : new UsageTags(request.Task, request.Run, request.Service, request.Parent, door.VisitorTagOf(context));
        // Who it answers to besides the key; a parent here that isn't the caller's is as if there were none.
        bool visitor = admitted is not null && !operatorsRun;
        string? visitorKey = door.VisitorKeyOf(context);
        Action<string>? admit = admitted is null ? null : door.AdmissionOf(context);

        if (await OpeningOwner.ForAsync(sessions, caller, parent, opener, visitor, cancellationToken) is not
            { } owner)
            return SessionErrors.Unknown(parent!);
        var asked = new SessionRequest(request?.Toolsets, tags, request?.Depth ?? 0, request?.RoleOrNull(),
            request?.Place(), pair, request?.Tool, format, replay, opener, request?.IdentityOrNull(),
            owner.Owner)
        { DefaultPairOnly = request?.DefaultPairOnly ?? false };
        if (ModelGate.CheckOpening(asked, engines.Pairs, caller) is { } held) return RefuseBadRequest(held);
        AgentSession session;
        try
        {
            // Every check passes before anything changes: an unknown pair is refused here, and a trial recorded again
            // is started afresh only once its chat has opened, so a refused retry leaves its recording for a replay.
            _ = engines.Resolve(pair);
            session = await sessions.CreateAsync(asked, admitted, visitorKey,
                ReplayResolution.FreshTrial(request, replay), cancellationToken);
        }
        catch (Exception ex) when (SessionOpening.IsRefusal(ex))
        {
            return SessionErrors.NotOpened(ex.Message, caller);
        }

        if (!cancellationToken.IsCancellationRequested) admit?.Invoke(session.Id);
        if (opener is not null)
        {
            var openedBy = new SessionOpenedByHoles(session.Id, LogContent.Of(opener.UserId),
                LogContent.Of(opener.TenantId));
            Log.Log(LogLevel.Information, ApiLogMessage.SessionOpenedBy, openedBy, tag: "API");
        }

        return new CreatedJson<SessionCreatedReply>($"{ApiMap.Version}/sessions/{session.Id}",
            SessionCreatedReply.Of(session) with { Secret = owner.Secret }, SessionJson.SnakeCase);
    }

    /// <summary>The session now; 404 for one this instance doesn't have, 503 for one that can't open now.</summary>
    public async Task<SessionAnswer> GetSession(string id, AgentSessions sessions, HttpContext http)
    {
        var found = await sessions.GetAsync(id, SessionCaller.Of(http));
        if (found.Session is not { } session) return SessionErrors.For(found, id);
        return TypedResults.Json(SessionReply.Of(session), SessionJson.SnakeCase);
    }

    /// <summary>
    /// The session's work, step by step: 404 for an unknown session, 503 for one that can't open now, 409 while it is
    /// still answering, since its conversation is being written.
    /// </summary>
    public async Task<WorkAnswer> GetSessionWork(string id, AgentSessions sessions, HttpContext http)
    {
        var found = await sessions.GetAsync(id, SessionCaller.Of(http));
        if (found.Session is not { } session) return SessionErrors.For(found, id);
        if (session.IsBusy) return RefuseBusy(session);
        return TypedResults.Json(SessionWorkReply.Of(session), SessionJson.SnakeCase);
    }

    /// <summary>Removes the session; 404 for one this instance doesn't have.</summary>
    public async Task<DeletedAnswer> DeleteSession(string id, AgentSessions sessions, HttpContext http)
    {
        if (!await sessions.RemoveAsync(id, SessionCaller.Of(http))) return SessionErrors.Unknown(id);
        return TypedResults.Json(new SessionDeletedReply(id, true), SessionJson.SnakeCase);
    }

    /// <summary>
    /// Cancels the session's running turn, saying whether there was one: 404 for an unknown session, 503 for one that
    /// can't open now.
    /// </summary>
    public async Task<CancelledAnswer> CancelSession(string id, AgentSessions sessions, HttpContext http)
    {
        var found = await sessions.GetAsync(id, SessionCaller.Of(http));
        if (found.Session is not { } session) return SessionErrors.For(found, id);
        return TypedResults.Json(new SessionCancelledReply(id, session.Cancel()), SessionJson.SnakeCase);
    }

    /// <summary>
    /// Answers a message as a stream of events: 400 for an empty one or an attachment with no name, 409 while the session
    /// is still answering, 404 for an unknown session, 503 for one that can't open now; a visitor's past the chat's
    /// messages is a 429, and one that is too long a 413.
    /// </summary>
    public async Task<TurnAnswer> SendMessage(string id, SendMessageRequest request, AgentSessions sessions,
        OpenDoor door, HttpContext http)
    {
        // A chat this instance no longer holds is read back from the store and opened again.
        var caller = SessionCaller.Of(http);
        var found = await sessions.GetAsync(id, caller);
        if (found.Session is not { } session) return SessionErrors.For(found, id);
        // A visitor's limits come first, before anything of the message is read, kept or sent to a model.
        if (VisitorLimits.RefusalFor(session, caller, request, door.Options) is { } overLimit) return overLimit;
        string prompt = TurnStream.BuildPrompt(request, limits);
        if (string.IsNullOrWhiteSpace(prompt)) return RefuseBadRequest(MessageText.Format(ApiUserText.EmptyMessage));
        if (request.CauseRefusal(limits, session.FromAVisitor) is { } badCause) return RefuseBadRequest(badCause);
        // A photo or a PDF is checked and kept before the turn starts, so a refused one starts nothing.
        if (!session.Files.TryKeep(request.Attachments ?? [], out string refusal)) return RefuseBadRequest(refusal);
        if (!session.TryStartTurn(http.RequestAborted, out var turn)) return RefuseBusy(session);
        // The stream ends the turn; one that breaks before it streams ends with the request.
        http.Response.RegisterForDispose(new HeldTurn(session, turn));

        // What the message says about where it came from and why, kept for the turn and the ones that go on from it.
        session.Keep(request);
        // The session keeps its attachments, so a later turn can still hand them to a subagent.
        foreach (var attachment in (request.Attachments ?? []).Where(attachment => attachment.Bytes is null))
            session.Remember(attachment.Name, attachment.Content);

        // Where the user is, said once, in the first message: per session, so not in the shared system prompt.
        if (session.Turns == 1 && session.Place is { Location: { } location } place)
        {
            var where = new UserPlaceHoles(location,
                place.TimeZone ?? host.Agent.HostTimeZone ?? TimeZoneInfo.Local.Id);
            prompt = $"{MessageText.Format(ApiModelText.UserPlace, where)}\n\n{prompt}";
        }

        // The engine paces the words when its host set Agent:StreamPace, and says so before the first word, so a page
        // leaves its own pacer off and the words are paced once.
        if (host.Agent.StreamPace) http.Response.Headers[ApiHeaders.StreamPaced] = ApiHeaders.StreamPacedOn;

        // The site's budgets, when it takes them, are asked before each of the turn's model requests.
        var budgets = http.RequestServices.GetService<IBudgetCheck>();
        // The chat's tags for this turn, a visitor's day worked out now, which the budgets and the ledger both read
        // so a chat open across midnight counts toward the new day everywhere.
        var turnTags = door.TagsForTurn(session.Id, session.Tags) with { Cause = session.Cause };
        // The turn runs for whom this request is, as the key gate let them in, whoever opened the chat.
        return TypedResults.ServerSentEvents(TurnStream.StreamTurnAsync(session.Engine, session, prompt, turn, _turns,
            sessions.TurnSaveFor(session, request), budgets, turnTags, SessionCaller.PrincipalOf(http)));
    }

    /// <summary>
    /// The stream format the body names; Claude's when there is no body, none for a name it doesn't know.
    /// </summary>
    private static StreamFormat? ReadFormat(CreateSessionRequest? request) =>
        request is null ? StreamFormat.Claude : request.StreamFormatOrNull();

    /// <summary>The 400 for a stream format that isn't one of ours, naming them.</summary>
    private static JsonHttpResult<ApiError> RefuseUnknownFormat(string? format)
    {
        var unknown = new UnknownStreamFormatHoles(format, string.Join(", ", SettingChoice.Names<StreamFormat>()));
        return RefuseBadRequest(MessageText.Format(ApiUserText.UnknownStreamFormat, unknown));
    }

    /// <summary>
    /// The 409 for a session that is still answering, naming it in the address to cancel it; logged with how long its
    /// turn has run and whether it was cancelled, so a stuck chat can be told apart from a busy one.
    /// </summary>
    internal static JsonHttpResult<ApiError> RefuseBusy(AgentSession session)
    {
        var refused =
            new TurnRefusedBusyHoles(session.Id, session.TurnSeconds ?? 0, session.TurnCancelled ? "yes" : "no");
        Log.Log(LogLevel.Warning, ApiLogMessage.TurnRefusedBusy, refused, tag: "API");
        var busy = new SessionBusyHoles(session.Id);
        return ApiErrors.Conflict(MessageText.Format(ApiUserText.SessionBusy, busy));
    }

    /// <summary>A 400 with its reason.</summary>
    private static JsonHttpResult<ApiError> RefuseBadRequest(string message) => ApiErrors.BadRequest(message);

    /// <summary>
    /// What a visitor's session is allowed to be: the open identity with its own toolsets, tagged for the ledger, and
    /// of the body only the place they shared. An operator's run gets the same agent, untagged as a visitor's, and
    /// keeps what its body says of the run and of where it was asked from.
    /// </summary>
    private static CreateSessionRequest NarrowToTheOpenIdentity(CreateSessionRequest? request, string identity,
        AgentEngineFactory engines, bool operatorsRun)
    {
        var who = engines.Catalog.Identity(identity);
        List<string> toolsets = who is null ? [] : [.. engines.Catalog.ToolsetsOf(who)];
        // Optional: an instance with no Agent:AgentPeers leaves it out, and the visitor still gets the identity.
        if (who is { Calls.Count: > 0 }) toolsets.Add($"{AgentSessions.AgentsToolset}{ToolsetCatalog.OptionalMark}");
        // An operator's run (an eval) keeps its run, its task and its recording, and is no visitor's session. A chat an
        // agent asks for in it keeps how deep it sits and the turn it was asked from, so it is held to the depth limit,
        // the chain of asks and an asked chat's rules; one asked for held stays held, since the mark only narrows.
        if (operatorsRun)
            return new CreateSessionRequest(request?.Task, request?.Run, null, toolsets, Depth: request?.Depth ?? 0,
                Parent: request?.Parent, Location: request?.Location, TimeZone: request?.TimeZone,
                Model: request?.Model, Effort: request?.Effort, Replay: request?.Replay, Identity: identity,
                DefaultPairOnly: request?.DefaultPairOnly ?? false);

        return new CreateSessionRequest(null, null, OpenDoor.LedgerService, toolsets, Location: request?.Location,
            TimeZone: request?.TimeZone, Identity: identity);
    }
}
