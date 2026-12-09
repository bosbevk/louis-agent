using System.Globalization;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.SubSessions;
using LouisAgent.Core.Delegation.SubSessions.Streams;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Core.Delegation.SubSessions.Peers;

/// <summary>
/// A sub-session's life on a peer: opened, sent the task, read to the end, kept for a follow-up or deleted. Every
/// failure is an answer the model can act on, never a crash, for the asked agents and the lookup agents alike.
/// </summary>
internal sealed class PeerSession(PeerHttp http, SubSessionMessenger messenger, TimeProvider time)
{
    /// <summary>
    /// How long a create still has once the turn is stopped: long enough to read the child's id so it can be
    /// deleted, short enough that a peer that hangs never holds a stopped chat.
    /// </summary>
    internal static readonly TimeSpan CreateGraceAfterStop = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long deleting a child may take: a peer that doesn't answer the delete leaves the child to its idle timeout,
    /// and never holds the turn that asked.
    /// </summary>
    internal static readonly TimeSpan DeleteWithin = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The whole path, built once per tool class: the peer's API, the messenger and the roll-up into
    /// <paramref name="usageSink"/>.
    /// </summary>
    public static PeerSession For(HttpClient http, string? apiKey, IUsageSink? usageSink, TimeProvider time,
        IReadOnlyDictionary<Uri, string>? keys = null)
    {
        var peer = new PeerHttp(http, apiKey, keys);
        return new PeerSession(peer, new SubSessionMessenger(peer, new UsageRollUp(usageSink, time)), time);
    }

    /// <summary>
    /// Opens a child on <paramref name="peer"/> with <paramref name="createBody"/>, sends
    /// <paramref name="messageBody"/> and reads the answer to the end; in a chat the child is kept on the registry
    /// and the answer carries its handle, else (or with <paramref name="keep"/> false: a lookup agent) it is deleted.
    /// </summary>
    public async Task<string> OpenAsync(Uri peer, string agent, CreateSessionRequest createBody,
        SendMessageRequest messageBody,
        IReadOnlyList<string> toolsets,
        string? role, SubSessionKind kind, string? toolUseId, UsageScope? scope, TimeSpan timeout,
        CancellationToken cancellationToken, bool keep = true)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        string? sessionId = null;
        Guid operation = Guid.NewGuid();
        bool outcomeUnknown = false;
        try
        {
            // Once sent, a stop gives the create a short grace rather than ending it, so the id of a child the peer has
            // already made is still read and deleted; a peer that hangs past the grace leaves it to its idle timeout.
            cancellationToken.ThrowIfCancellationRequested();
            using var createTimeout = new CancellationTokenSource(timeout, time);
            using var onStop = cancellationToken.Register(() => createTimeout.CancelAfter(CreateGraceAfterStop));
            outcomeUnknown = true;
            using var created = await CreateAsync(peer, createBody, operation, createTimeout.Token);
            string createdBody = await created.Content.ReadAsStringAsync(createTimeout.Token);
            if (!created.IsSuccessStatusCode)
            {
                outcomeUnknown = false;
                // A stop that came during the create is the answer, whatever the peer said.
                cancellationToken.ThrowIfCancellationRequested();
                var refused = new SubSessionRefusedHoles(kind.Label, (int)created.StatusCode,
                    PeerHttp.ErrorText(createdBody));
                return MessageText.Format(SubSessionToolMessage.SubSessionRefused, refused);
            }

            // The API's reply, read typed; a peer that answers anything else is the unreadable case below.
            var opened = JsonSerializer.Deserialize<SessionCreatedReply>(createdBody, SessionJson.SnakeCase);
            string noSession = MessageText.Format(SubSessionToolMessage.NoSessionOpened);
            sessionId = opened?.SessionId is { Length: > 0 } id ? id : throw new JsonException(noSession);
            outcomeUnknown = false;
            // The id is held now, so a stop that came during the create is taken here and the finally deletes it.
            cancellationToken.ThrowIfCancellationRequested();
            // The role it opened with, as the peer reports it, else the one passed; a role is never derived.
            string? reported = opened.Role ?? role;
            // The toolsets it loaded, as the peer reports them: a role may add its own to the ones sent.
            IReadOnlyList<string> loaded = opened.Toolsets is { Count: > 0 } reportedToolsets
                ? reportedToolsets
                : toolsets;

            var reply = await messenger.AnswerAsync(peer, sessionId, messageBody, kind, toolUseId, scope,
                timeoutSource.Token);
            if (reply.Failure is not null) return reply.Failure;
            if (keep && SubSessionRegistry.Current is { } registry)
            {
                // The chat keeps the child, with its context and cached prefix, for a follow-up. The entry's
                // closer is this tool's delete, so the registry never speaks HTTP; the finally below leaves it alone.
                string kept = sessionId;
                var entry = new OpenSubSession(peer, kept, agent, loaded, reported, () => DeleteAsync(peer, kept))
                {
                    Kind = kind.Kind,
                    Llm = kind.Llm,
                    Address = kind.Address,
                    Work = new AgentWork(reply.Events),
                    SeenAsks = 1
                };
                string handle = await registry.AddAsync(entry);
                sessionId = null;
                return kind.KeptAnswer(entry with { Handle = handle }, reply);
            }

            return kind.Answer(reply);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return AnswerTimedOut(kind, timeout);
        }
        catch (HttpRequestException ex)
        {
            // A stopped turn ends as a stop, whatever went wrong with the peer as it stopped.
            cancellationToken.ThrowIfCancellationRequested();
            return AnswerFailed(kind, ex);
        }
        catch (Exception ex) when (IsUnreadable(ex))
        {
            cancellationToken.ThrowIfCancellationRequested();
            return AnswerUnreadable(kind, ex);
        }
        finally
        {
            // Always, success or not, unless the chat kept it, so a peer never keeps a child nobody will use; its own
            // idle timeout is the fallback.
            if (sessionId is not null) await DeleteAsync(peer, sessionId);
            else if (outcomeUnknown) await DeletePathAsync(peer, $"v1/sessions/operations/{operation:D}");
        }
    }

    /// <summary>Retries a transport failure just once with the same id while the create still has time.</summary>
    private async Task<HttpResponseMessage> CreateAsync(Uri peer, CreateSessionRequest body, Guid operation,
        CancellationToken cancellationToken)
    {
        try
        {
            return await SendCreate(peer, body, operation, cancellationToken);
        }
        catch (HttpRequestException) when (!cancellationToken.IsCancellationRequested)
        {
            return await SendCreate(peer, body, operation, cancellationToken);
        }
    }

    /// <summary>Sends the create with an id the caller can use even if the reply is lost.</summary>
    private async Task<HttpResponseMessage> SendCreate(Uri peer, CreateSessionRequest body, Guid operation,
        CancellationToken cancellationToken)
    {
        using var request = http.Request(HttpMethod.Post, new Uri(peer, "v1/sessions"), body);
        request.Headers.Add(CreateSessionRequest.OperationHeader, operation.ToString("D"));
        return await http.SendAsync(request, cancellationToken).WaitAsync(cancellationToken);
    }

    /// <summary>
    /// Sends a follow-up to a kept child. One that is still answering stays open and the model waits; one the peer no
    /// longer has is forgotten and started again by <paramref name="startOver"/>; one that fails is closed.
    /// </summary>
    public async Task<string> ContinueAsync(SubSessionRegistry registry, OpenSubSession open,
        SendMessageRequest messageBody,
        SubSessionKind kind,
        string? toolUseId, UsageScope? scope, TimeSpan timeout, CancellationToken cancellationToken,
        Func<Task<string>> startOver)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        bool keep = false;
        try
        {
            var reply = await messenger.AnswerAsync(open.Peer, open.SessionId, messageBody, kind, toolUseId, scope,
                timeoutSource.Token);
            if (reply.RefusedStatus == 404)
            {
                // The peer dropped it (idle, or restarted): nothing to close, and the caller starts a new one.
                registry.Remove(open.Handle);
                return await startOver();
            }

            if (reply.RefusedStatus == 409)
            {
                // Still answering an earlier message: its turn is fine, so it stays open for the next try.
                keep = true;
                var busy = new SubSessionBusyHoles(kind.Label);
                return MessageText.Format(SubSessionToolMessage.SubSessionBusy, busy);
            }

            if (reply.Failure is not null) return reply.Failure;
            keep = true;
            // What it did for this message joins what it did before, in the chat's own copy.
            registry.Update(open.Handle,
                kept => kept with { Work = kept.Work.Then(reply.Events), SeenAsks = kept.SeenAsks + 1 });
            return kind.KeptAnswer(open, reply);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return AnswerTimedOut(kind, timeout);
        }
        catch (HttpRequestException ex)
        {
            return AnswerFailed(kind, ex);
        }
        catch (Exception ex) when (IsUnreadable(ex))
        {
            return AnswerUnreadable(kind, ex);
        }
        finally
        {
            // A follow-up that failed or timed out leaves the peer's turn in an unknown state: closed (the delete
            // cancels it), so the next child starts clean. Removed first, so a 404 above (already removed) closes
            // nothing.
            if (!keep && registry.Remove(open.Handle)) await open.Close();
        }
    }

    /// <summary>The answer for a child that didn't finish in the time it had.</summary>
    private static string AnswerTimedOut(SubSessionKind kind, TimeSpan timeout)
    {
        var late = new SubSessionTimedOutHoles(kind.Label,
            timeout.TotalMinutes.ToString("0.##", CultureInfo.InvariantCulture));
        return MessageText.Format(SubSessionToolMessage.SubSessionTimedOut, late);
    }

    /// <summary>The answer for a peer that couldn't be reached.</summary>
    private static string AnswerFailed(SubSessionKind kind, HttpRequestException failure)
    {
        var failed = new SubSessionFailedHoles(kind.Label, failure.Message);
        return MessageText.Format(SubSessionToolMessage.SubSessionFailed, failed);
    }

    /// <summary>Whether a failure says the peer answered something other than its API's JSON.</summary>
    private static bool IsUnreadable(Exception failure) =>
        failure is JsonException or KeyNotFoundException or InvalidOperationException or FormatException;

    /// <summary>The answer for a reply that couldn't be read.</summary>
    private static string AnswerUnreadable(SubSessionKind kind, Exception failure)
    {
        var unreadable = new SubSessionUnreadableHoles(kind.Label, failure.Message);
        return MessageText.Format(SubSessionToolMessage.SubSessionUnreadable, unreadable);
    }

    /// <summary>
    /// Deletes a child on its peer; a peer that can't be reached, or doesn't answer in time, is left to its own idle
    /// timeout.
    /// </summary>
    private Task DeleteAsync(Uri peer, string sessionId) =>
        DeletePathAsync(peer, $"v1/sessions/{Uri.EscapeDataString(sessionId)}");

    /// <summary>Deletes a child or cancels its create within the same cleanup budget.</summary>
    private async Task DeletePathAsync(Uri peer, string path)
    {
        // Its own time, never the turn's token: the turn may be stopped already, and the child should still go.
        using var deleteTimeout = new CancellationTokenSource(DeleteWithin, time);
        try
        {
            using var delete = http.Request(HttpMethod.Delete, new Uri(peer, path), null);
            using var _ = await http.SendAsync(delete, deleteTimeout.Token).WaitAsync(deleteTimeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException || deleteTimeout.IsCancellationRequested)
        {
        }
    }
}
