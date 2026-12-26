using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Abstractions.Logging;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Opening;
using LouisAgent.Api.Messages.Holes.Pairs;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions.Opening;
using LouisAgent.Api.Sessions.Prompts;
using LouisAgent.Api.Sessions.Store;
using LouisAgent.SessionStream.Wire.Requests;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.Toolsets;
using System.Collections.Concurrent;
using LouisAgent.Api.Sessions.Store.Records;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Logging;
using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Api.Sessions;

/// <summary>
/// The sessions this instance is serving, in memory, each written through a store so a restart doesn't end it; idle
/// ones are dropped from memory so it doesn't grow forever. Each session gets the engine of the toolsets it asks for,
/// from <see cref="AgentEngineFactory"/>, and keeps to the API's limits: a session nobody has used for the host's
/// idle time is dropped at the next create, with the sub-sessions it kept, and each keeps its attachments to the
/// host's length.
/// </summary>
/// <param name="engines">The engine of each toolset list, and what every engine shares.</param>
/// <param name="limits">The API's limits, which every session keeps to.</param>
/// <param name="store">Where the sessions are kept beyond this process; one in memory when none is given.</param>
internal sealed class AgentSessions(AgentEngineFactory engines, ApiLimits limits, ISessionStore? store = null)
{
    /// <summary>
    /// Where the sessions are kept beyond this process: the host's, or one in memory when none is given.
    /// </summary>
    private readonly ISessionStore _store = store ?? new InMemorySessionStore();

    /// <summary>The API's log, for a stored chat this host can't bring back.</summary>
    private static readonly ILogger Log = AgentLogging.LoggerFactory.CreateLogger("LouisAgent.Api.Sessions");

    /// <summary>What a session created without <c>toolsets</c> loads: self-extension only.</summary>
    public static readonly IReadOnlyList<string> DefaultToolsets = [CoreToolset.Skills.Wire()];

    /// <summary>
    /// The toolset that asks another agent; every session may load it but a lookup agent's, which asks no one.
    /// </summary>
    public static readonly string AgentsToolset = CoreToolset.Agents.Wire();

    private readonly ConcurrentDictionary<string, AgentSession> _sessions = new();

    /// <summary>
    /// Opens the session the request asks for (<see cref="SessionOpening"/> holds its steps and its refusals), then
    /// keeps it, in memory and in the store; idle sessions are dropped from memory first, so it doesn't grow.
    /// An eval trial's session is never stored: it replays from its recordings and has no next day.
    /// </summary>
    /// <param name="request">What the session is asked to open with.</param>
    /// <param name="admittedAs">The identity the open door opened it as, for a visitor; none with the key.</param>
    /// <param name="visitorKey">
    /// The visitor's stable key, which the store keeps so a restart can't give the chat to someone else.
    /// </param>
    /// <param name="freshTrial">
    /// The eval's trial it records again, started afresh once it opens; none for any other.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the store's write. A peer create still receives the allocated id for cleanup.
    /// </param>
    public async Task<AgentSession> CreateAsync(SessionRequest request, string? admittedAs = null,
        string? visitorKey = null, string? freshTrial = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var opening = new SessionOpening(engines, request, Get, limits);
        var session = opening.Open();
        // Only once it has opened, and before anyone can reach it, so a refused retry leaves its recording as it was.
        if (freshTrial is not null && engines.Context.Replay is { } recordings)
            await recordings.StartTrialAsync(freshTrial, cancellationToken);

        DropIdle(DateTimeOffset.UtcNow);
        _sessions[session.Id] = session;
        if (request.Replay is null)
        {
            string systemPrompt = session.Conversation.Messages[0].Text;
            // The pair it opened on is kept, the host's own too, so a later change of the host's model can't move it.
            var stored = new StoredSession(session.Id, request with { Pair = session.Pair }, session.CreatedAt,
                systemPrompt, admittedAs, visitorKey);
            try
            {
                await _store.SaveOpeningAsync(stored, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Still return the allocated id so the owner of the timed-out create can revoke it by id.
                return session;
            }
        }

        return session;
    }

    /// <summary>The session by its id, if this instance holds it in memory.</summary>
    public AgentSession? Get(string id) => _sessions.GetValueOrDefault(id);

    /// <summary>
    /// Who a chat answers to besides the key, from memory or from how it opened in the store, without opening it;
    /// none when neither has it.
    /// </summary>
    public async Task<ChatOwner?> FindOwnerAsync(string id, CancellationToken cancellationToken = default)
    {
        if (Get(id) is { } held) return held.Owner;
        if (await _store.LoadAsync(id, cancellationToken) is not { } saved) return null;
        return saved.Session.Opening.Owner ?? ChatOwner.KeyOnly;
    }

    /// <summary>
    /// The session by its id, for a caller it answers to: from memory, or read back from the store after a restart or
    /// an idle drop and opened again under the same id, or why it can't be opened right now; none for anyone else, as
    /// for a chat that never was.
    /// </summary>
    public async Task<FoundSession> GetAsync(string id, SessionCaller caller,
        CancellationToken cancellationToken = default)
    {
        if (Get(id) is { } held) return held.Owner.AnswersTo(caller) ? new FoundSession(held) : FoundSession.None;
        if (await FindSavedAsync(id, caller, cancellationToken) is not { } saved) return FoundSession.None;
        return Resume(saved, caller);
    }

    /// <summary>
    /// What a chat was opened for, for a caller it answers to, without opening it, so a chat that can't open now still
    /// has its tags; none for anyone else, as for a chat that never was.
    /// </summary>
    public async Task<UsageTags?> FindTagsAsync(string id, SessionCaller caller,
        CancellationToken cancellationToken = default)
    {
        if (Get(id) is { } held) return held.Owner.AnswersTo(caller) ? held.Tags : null;
        if (await FindSavedAsync(id, caller, cancellationToken) is not { } saved) return null;
        // As a session opened from this request carries them.
        return saved.Session.Opening.Tags ?? UsageTags.None;
    }

    /// <summary>
    /// A chat as the store holds it, for a caller it answers to; none, with the operator told why, when a part of it
    /// doesn't read back or it may no longer run on its pair, and none for anyone else.
    /// </summary>
    private async Task<SavedSession?> FindSavedAsync(string id, SessionCaller caller,
        CancellationToken cancellationToken)
    {
        if (await _store.LoadAsync(id, cancellationToken) is not { } saved) return null;
        // Who it answers to is read first, so a stranger's ask opens nothing and logs nothing.
        var owner = saved.Session.Opening.Owner ?? ChatOwner.KeyOnly;
        if (!owner.AnswersTo(caller)) return null;

        if (saved.Session.Unreadable is { } unreadable)
        {
            var notRead = new StoredChatUnreadableHoles(saved.Session.Id, unreadable.Field.Wire(), unreadable.Words);
            Log.Log(LogLevel.Warning, ApiLogMessage.StoredChatUnreadable, notRead, tag: "API");
            return null;
        }

        var pair = saved.Session.Opening.Pair;
        if (!engines.Pairs.Offers(pair) || !ModelGate.KeepsOnReturn(saved.Session.Opening, engines.Pairs))
        {
            var gone = new StoredChatPairGoneHoles(saved.Session.Id, pair?.Text ?? ModelPairs.NoPair);
            Log.Log(LogLevel.Warning, ApiLogMessage.StoredChatPairGone, gone, tag: "API");
            return null;
        }

        return saved;
    }

    /// <summary>
    /// A stored chat opened again from the request it opened with, its turns restored; when this host can't honour that
    /// request right now, why, in words this caller may read.
    /// </summary>
    private FoundSession Resume(SavedSession saved, SessionCaller caller)
    {
        AgentSession session;
        try
        {
            session = new SessionOpening(engines, saved.Session.Opening, Get, limits).Open(saved.Session.Id);
        }
        catch (Exception refused) when (SessionOpening.IsRefusal(refused))
        {
            var notOpened = new StoredChatNotOpenedHoles(saved.Session.Id, refused.Message);
            Log.Log(LogLevel.Warning, ApiLogMessage.StoredChatNotOpened, notOpened, tag: "API");
            return new FoundSession(Session: null,
                caller.DescribeRefusal(refused.Message, ApiUserText.ChatNotOpenedNow));
        }

        session.Restore(saved);
        // Two messages for the same chat at once resume it once: the first one kept is the one both get.
        return new FoundSession(_sessions.GetOrAdd(session.Id, session));
    }

    /// <summary>
    /// Ends a session the caller may end, one that can't be opened again too; false when there is none by that id
    /// that answers to them.
    /// </summary>
    public async Task<bool> RemoveAsync(string id, SessionCaller caller, CancellationToken cancellationToken = default)
    {
        if (await FindOwnerAsync(id, cancellationToken) is not { } owner) return false;
        if (!owner.AnswersTo(caller)) return false;
        await RemoveAsync(id, cancellationToken);
        return true;
    }

    /// <summary>
    /// Whether this instance has the chat, in memory or in its store, and the identity a visitor's chat was admitted
    /// as and their stable key, for the open door.
    /// </summary>
    public async Task<SessionHolding> HoldingAsync(string id, CancellationToken cancellationToken = default)
    {
        if (await _store.LoadAsync(id, cancellationToken) is { } saved)
            return new SessionHolding(true, saved.Session.AdmittedAs, saved.Session.VisitorKey);
        return new SessionHolding(Get(id) is not null, null);
    }

    /// <summary>
    /// Ends a session and the sub-sessions it kept, when this instance holds it, and forgets it in the store.
    /// </summary>
    private async Task RemoveAsync(string id, CancellationToken cancellationToken)
    {
        if (_sessions.TryRemove(id, out var session)) Forget(session);
        await _store.DeleteAsync(id, cancellationToken);
    }

    /// <summary>
    /// How a turn of this session is saved when it ends: from the history as it stands now, with the message's text
    /// attachments as the chat keeps them, cut at the host's length, the last of a name kept; none for an eval trial's
    /// session, which is never stored.
    /// </summary>
    public TurnSave? TurnSaveFor(AgentSession session, SendMessageRequest? request = null)
    {
        if (session.Replay is not null) return null;
        var text = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var attachment in (request?.Attachments ?? []).Where(attachment => attachment.Bytes is null))
            text[attachment.Name] = AttachmentCut.Of(attachment.Content ?? string.Empty, limits).Kept;
        return new TurnSave(_store, session.Conversation.Messages.Count, text);
    }

    /// <summary>
    /// Drops every session idle at <paramref name="now"/>, with the sub-sessions it kept; returns how many.
    /// </summary>
    internal int DropIdle(DateTimeOffset now)
    {
        int dropped = 0;
        foreach (var idle in _sessions.Values.Where(s => !s.IsBusy && now - s.LastActivity > limits.IdleChat))
        {
            if (!_sessions.TryRemove(idle.Id, out var session)) continue;
            Forget(session);
            dropped++;
        }

        return dropped;
    }

    /// <summary>
    /// Stops the session's turn and closes its kept sub-sessions on the peer; the closing never blocks the caller.
    /// </summary>
    private static void Forget(AgentSession session)
    {
        session.Cancel();
        _ = session.SubSessions.CloseAllAsync();
    }
}
