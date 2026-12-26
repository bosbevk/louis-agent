using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions.Files;
using LouisAgent.Api.Sessions.Prompts;
using LouisAgent.Api.Sessions.Streaming;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Usage.Records;
using System.Collections.Concurrent;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Agent.Tools;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Usage.Sessions;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.SessionStream.Wire.Requests.Windows;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Sessions;

/// <summary>
/// One conversation: its engine (the toolsets it chose, fixed for its lifetime), its history and the turn in progress,
/// if any. It keeps to the API's limits, the attachments it keeps cut to the host's length.
/// </summary>
internal sealed class AgentSession(
    string id,
    AgentEngine engine,
    IReadOnlyList<string> toolsets,
    int depth,
    UsageTags tags,
    SubSessionRegistry subSessions,
    ApiLimits limits,
    string? role = null,
    UserPlace? place = null,
    ModelPair? pair = null,
    string? tool = null,
    StreamFormat format = StreamFormat.Claude,
    SessionReplay? replay = null,
    SessionOpener? opener = null,
    TurnIdentity? who = null,
    TimeProvider? clock = null,
    bool heldToTheDefault = false)
{
    /// <summary>The clock a turn's start is read from; the system's unless a test gives its own.</summary>
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <summary>
    /// When the running turn began, for the line logged when a message is refused while it runs; none between turns.
    /// </summary>
    public DateTimeOffset? TurnStartedAt { get; private set; }

    /// <summary>Whether the running turn was asked to stop; a refusal logs it.</summary>
    public bool TurnCancelled => Volatile.Read(ref _activeTurn) is { IsCancellationRequested: true };

    /// <summary>How long the running turn has run, in whole seconds; none between turns.</summary>
    public int? TurnSeconds => TurnStartedAt is { } began ? (int)(_clock.GetUtcNow() - began).TotalSeconds : null;

    /// <summary>
    /// Who this session is: the identity it named, or the one its role belongs to, whether it's a demonstration,
    /// whether it's a visitor's, by the tag the door gave it, and whether it may ask agents only on the host's default
    /// pair. Each turn runs as it, so a visitor's turn approves nothing; a held session with no identity still runs as
    /// one, under no identity's name, so neither mark ever rests on a name.
    /// </summary>
    public TurnIdentity? Who { get; } = WhoOf(who, tags, heldToTheDefault);

    /// <summary>Who this session is, by name; none when it names no identity.</summary>
    public string? Identity => Who?.Name is { Length: > 0 } name ? name : null;

    /// <summary>
    /// The session's turn identity, a visitor's by the door's tag and held to the default when a visitor's or opened
    /// so, with an identity or none.
    /// </summary>
    private static TurnIdentity? WhoOf(TurnIdentity? who, UsageTags tags, bool heldToTheDefault)
    {
        bool visitor = tags.Service == OpenDoor.LedgerService;
        bool held = visitor || heldToTheDefault;
        if (who is not null)
            return who with
            {
                IsVisitor = visitor,
                HeldToTheDefault = held
            };
        if (!held) return null;
        return new TurnIdentity(string.Empty, IsDemonstration: false)
        {
            IsVisitor = visitor,
            HeldToTheDefault = true
        };
    }

    /// <summary>Held while a turn runs, or an answer is recorded, so only one of them happens at a time.</summary>
    private readonly SemaphoreSlim _turnLock = new(1, 1);

    /// <summary>The running turn's cancellation, so a cancel reaches it; none between turns.</summary>
    private CancellationTokenSource? _activeTurn;

    /// <summary>The session's id, in its address.</summary>
    public string Id { get; } = id;

    /// <summary>The signed-in person who opened it, or null for a session a key opened.</summary>
    public SessionOpener? Opener { get; } = opener;

    /// <summary>Who the chat answers to besides the key.</summary>
    public ChatOwner Owner { get; init; } = ChatOwner.KeyOnly;

    /// <summary>
    /// Whether the admin's own browser opened it. The browser says so right after opening, behind the admin key, so
    /// the overview can tell the admin's talks from visitors'.
    /// </summary>
    public bool FromTheAdmin { get; private set; }

    /// <summary>Marks the session as the admin's own.</summary>
    public void MarkFromTheAdmin() => FromTheAdmin = true;

    /// <summary>
    /// Whether a site visitor opened it: the open door admitted it and tagged it as the door's. An operator's run
    /// through the door goes untagged, so it isn't one.
    /// </summary>
    public bool FromAVisitor => Tags.Service == OpenDoor.LedgerService;

    /// <summary>
    /// Whether this is the operator's own chat, the only one whose lines may be commands: never a visitor's, nor one an
    /// agent asked for, which sits below another or names the turn it was asked from.
    /// </summary>
    public bool TakesCommands => !FromAVisitor && Depth == 0 && Tags.Parent is null;

    /// <summary>
    /// The format this session's events are written in, chosen when it opened and kept for its lifetime.
    /// </summary>
    public StreamFormat StreamFormat { get; } = format;

    /// <summary>
    /// The engine of this session's toolset profile, shared with every session that chose the same toolsets.
    /// </summary>
    public AgentEngine Engine { get; } = engine;

    /// <summary>The toolsets the session loaded, normalised (sorted, lowercase).</summary>
    public IReadOnlyList<string> Toolsets { get; } = toolsets;

    /// <summary>0 for a session a client opened; one more for each agent asked below it.</summary>
    public int Depth { get; } = depth;

    /// <summary>
    /// The agents this session was asked through, the first one first, and its own last: an ask from it is refused
    /// for an agent already here.
    /// </summary>
    public IReadOnlyList<string> Chain { get; init; } = [];

    /// <summary>
    /// The pages of the agents' windows on the visitor's screen, from their last message: an ask to one of those
    /// agents sends it its page.
    /// </summary>
    public IReadOnlyList<WindowPageRequest> Windows { get; set; } = [];

    /// <summary>The page the latest message came from: its address and part of the site go in the turn log.</summary>
    public PageRequest? Page { get; set; }

    /// <summary>
    /// The cause the host gave the latest message, kept in memory only: a turn that goes on after the person's answers
    /// carries it, and none after the API restarted. It is never the session's id.
    /// </summary>
    public string? Cause { get; set; }

    /// <summary>
    /// Keeps what a message says about itself: the windows on the visitor's screen, for an ask to one of them this
    /// turn; the page it came from, for the turn's line in the log, where a message that sends none keeps the last
    /// one's; and its cause.
    /// </summary>
    public void Keep(SendMessageRequest request)
    {
        Windows = request.Windows ?? [];
        Page = request.Page ?? Page;
        Cause = request.Cause;
    }

    /// <summary>The role the session chose, or null for the default voice.</summary>
    public string? Role { get; } = role;

    /// <summary>Where the user is, when they shared it: set for every turn; the first message says it.</summary>
    public UserPlace? Place { get; } = place;

    /// <summary>
    /// What the session does with the web, resolved when it opened; null for a live chat and for an eval that leaves
    /// the web live.
    /// </summary>
    public SessionReplay? Replay { get; } = replay;

    /// <summary>
    /// The pair the session runs on: the one it asked for, or the host's own; none on a host that names no profile.
    /// </summary>
    public ModelPair? Pair { get; } = pair;

    /// <summary>A lookup agent's one tool (at depth 2); null for every other session, which has toolsets.</summary>
    public string? Tool { get; } = tool;

    /// <summary>The API's limits, which this chat keeps to.</summary>
    public ApiLimits Limits { get; } = limits;

    /// <summary>The text attachments kept, by name, whatever the case of its letters.</summary>
    private readonly ConcurrentDictionary<string, string> _attachments = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The files attached in this conversation, by name, for an agent it asks (<see cref="SessionAttachments"/>).
    /// </summary>
    public IReadOnlyDictionary<string, string> Attachments => _attachments;

    /// <summary>
    /// The agents this chat keeps open for a follow-up, as many as the host's limit: current for each turn, so
    /// <c>AskAgent</c> keeps them and finds them again by address; closed on the peer when the chat is removed or
    /// dropped as idle.
    /// </summary>
    public SubSessionRegistry SubSessions { get; } = subSessions;

    /// <summary>
    /// The photos and PDFs sent in this chat, by name, for a tool that reads one; checked against the host's sizes
    /// before they are kept.
    /// </summary>
    public SessionFileStore Files { get; } = new(limits);

    /// <summary>
    /// Brings back a chat read from the store: the system prompt it was saved with, today's tools and whether
    /// they moved since its turns were sent, its turns' messages in order, their text attachments, and its turn count
    /// from its newest kept turn's number, so its next turn runs as if nothing happened and is kept under a new number.
    /// </summary>
    public void Restore(SavedSession saved)
    {
        var turns = saved.Turns;
        // Every turn's mark: a chat that lived through a release holds turns sent the older tools as well as today's.
        List<ToolsFingerprint> savedTools = [.. turns.Select(turn => turn.Tools).OfType<ToolsFingerprint>().Distinct()];
        List<ChatMessage> said = [.. turns.SelectMany(turn => turn.Messages)];
        Conversation = Engine.ResumeConversation(saved.Session.SystemPrompt, savedTools, said);
        foreach (var (name, content) in turns.SelectMany(turn => turn.Attachments)) Remember(name, content);

        Turns = saved.LastTurnNumber;
    }

    /// <summary>
    /// Keeps an attachment for later turns, cut at the host's length as the prompt cuts it; the same name again
    /// replaces it.
    /// </summary>
    public void Remember(string name, string? content) =>
        _attachments[name] = AttachmentCut.Of(content ?? string.Empty, Limits).Kept;

    /// <summary>The chat itself: everything said in it, the system prompt first.</summary>
    public Conversation Conversation { get; private set; } = engine.StartConversation();

    /// <summary>
    /// What the caller said the session is for (e.g. the orchestrator's fix and run); on every usage record.
    /// </summary>
    public UsageTags Tags { get; } = tags;

    /// <summary>When the session opened.</summary>
    public DateTimeOffset CreatedAt { get; } = DateTimeOffset.UtcNow;

    /// <summary>When a turn last started or ended, so an idle session can be dropped.</summary>
    public DateTimeOffset LastActivity { get; private set; } = DateTimeOffset.UtcNow;

    /// <summary>A turn is running, or an answer is being recorded.</summary>
    public bool IsBusy => _turnLock.CurrentCount == 0;

    /// <summary>Messages started in this session; the current one's number is the usage ledger's turn.</summary>
    public int Turns { get; private set; }

    /// <summary>
    /// The usage of the session's finished turns, for /usage and GET /v1/sessions/{id}, in the display currency.
    /// </summary>
    public UsageSession Usage { get; } = new(engine.Display);

    /// <summary>Starts a turn unless one is already running; the turn stops if the client disconnects.</summary>
    public bool TryStartTurn(CancellationToken requestAborted, out CancellationTokenSource turn)
    {
        turn = null!;
        if (!_turnLock.Wait(0)) return false;

        turn = CancellationTokenSource.CreateLinkedTokenSource(requestAborted);
        _activeTurn = turn;
        TurnStartedAt = _clock.GetUtcNow();
        Turns++;
        LastActivity = DateTimeOffset.UtcNow;
        return true;
    }

    /// <summary>
    /// Numbers what the running turn saves from here on as the next turn: the person's answers were kept under its
    /// number before their calls ran, so the rest of it is kept under a number of its own.
    /// </summary>
    public void NumberNextTurn() => Turns++;

    /// <summary>
    /// Does this while no turn runs, holding the turn's lock, so it never meets a turn halfway and two of them take
    /// turns; false, and nothing done, while a turn runs. It isn't a turn, so the count of turns stays as it is.
    /// </summary>
    public bool TryWhileIdle<T>(Func<T> work, out T result)
    {
        result = default!;
        if (!_turnLock.Wait(0)) return false;
        try
        {
            result = work();
            return true;
        }
        finally
        {
            _turnLock.Release();
        }
    }

    /// <summary>
    /// Does this awaited work while no turn runs, holding the turn's lock as <see cref="TryWhileIdle{T}"/> does;
    /// none, and nothing done, while a turn runs.
    /// </summary>
    public async Task<T?> WhileIdleAsync<T>(Func<Task<T>> work) where T : class
    {
        if (!_turnLock.Wait(0)) return null;
        try
        {
            return await work();
        }
        finally
        {
            _turnLock.Release();
        }
    }

    /// <summary>
    /// Ends the turn this session began, so the next one may start; a turn that ended before is left as it is.
    /// </summary>
    public void EndTurn(CancellationTokenSource turn)
    {
        // Only the running turn holds the lock, so ending an old one again must not let go of a newer one's.
        if (Interlocked.CompareExchange(ref _activeTurn, null, turn) != turn) return;
        TurnStartedAt = null;
        turn.Dispose();
        LastActivity = DateTimeOffset.UtcNow;
        _turnLock.Release();
    }

    /// <summary>
    /// Ends a turn refused before anything of it ran, such as a continue while a request still waits: the lock goes
    /// back, and so does its number, so a refusal never counts as a turn.
    /// </summary>
    public void GiveBackTurn(CancellationTokenSource turn)
    {
        Turns--;
        EndTurn(turn);
    }

    /// <summary>Stops the turn in progress; returns false when there is none.</summary>
    public bool Cancel()
    {
        if (Volatile.Read(ref _activeTurn) is not { } turn) return false;
        try
        {
            turn.Cancel();
        }
        catch (ObjectDisposedException)
        {
            return false;
        }

        return true;
    }
}
