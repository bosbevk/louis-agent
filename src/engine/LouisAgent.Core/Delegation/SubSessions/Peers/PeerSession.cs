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
/// A sub-session's life on a peer (S, CL15): opened, sent the task, read to the end, kept for a follow-up (F26) or
/// deleted. Every failure is an answer the model can act on, never a crash. Shared by the asked agents (depth 1) and
/// the lookup agents (F30, depth 2).
/// </summary>
internal sealed class PeerSession(PeerHttp http, SubSessionMessenger messenger)
{
    /// <summary>
    /// The whole path, built once per tool class: the peer's API, the messenger and the roll-up into
    /// <paramref name="usageSink"/>.
    /// </summary>
    public static PeerSession For(HttpClient http, string? apiKey, IUsageSink? usageSink, TimeProvider time,
        IReadOnlyDictionary<Uri, string>? keys = null)
    {
        var peer = new PeerHttp(http, apiKey, keys);
        return new PeerSession(peer, new SubSessionMessenger(peer, new UsageRollUp(usageSink, time)));
    }

    /// <summary>
    /// Opens a child on <paramref name="peer"/> with <paramref name="createBody"/>, sends
    /// <paramref name="messageBody"/> and reads the answer to the end; in a chat the child is kept on the registry
    /// (F26) and the answer carries its handle, else (or with <paramref name="keep"/> false: a lookup agent) it is
    /// deleted.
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
        try
        {
            // A turn already stopped opens nothing. Once sent, the create waits only on its timeout, never the stop: a
            // stop that lands while the peer answers would lose the id of a child it has already made, and the finally
            // couldn't delete it. The stop is taken just below, once the id is held.
            cancellationToken.ThrowIfCancellationRequested();
            using var createTimeout = new CancellationTokenSource(timeout);
            using var create = http.Request(HttpMethod.Post, new Uri(peer, "v1/sessions"), createBody);
            using var created = await http.SendAsync(create, createTimeout.Token);
            string createdBody = await created.Content.ReadAsStringAsync(createTimeout.Token);
            if (!created.IsSuccessStatusCode)
            {
                var refused = new SubSessionRefusedHoles(kind.Label, (int)created.StatusCode,
                    PeerHttp.ErrorText(createdBody));
                return MessageText.Format(SubSessionToolMessage.SubSessionRefused, refused);
            }

            // The API's reply, read typed; a peer that answers anything else is the unreadable case below.
            var opened = JsonSerializer.Deserialize<SessionCreatedReply>(createdBody, SessionJson.SnakeCase);
            sessionId = opened?.SessionId is { Length: > 0 } id ? id : throw new JsonException("no session_id");
            cancellationToken.ThrowIfCancellationRequested();
            // The role it opened with, as the peer reports it (the one passed: CL10, a role is never derived).
            string? reported = opened.Role ?? role;
            // F34: the toolsets it loaded, as the peer reports them: a role may add its own to the ones sent.
            IReadOnlyList<string> loaded = opened.Toolsets is { Count: > 0 } reportedToolsets
                ? reportedToolsets
                : toolsets;

            var reply = await messenger.AnswerAsync(peer, sessionId, messageBody, kind, toolUseId, scope,
                timeoutSource.Token);
            if (reply.Failure is not null) return reply.Failure;
            if (keep && SubSessionRegistry.Current is { } registry)
            {
                // F26: the chat keeps the child, with its context and cached prefix, for a follow-up. The entry's
                // closer is this tool's delete, so the registry never speaks HTTP; the finally below leaves it alone.
                string kept = sessionId;
                var entry = new OpenSubSession(peer, kept, agent, loaded, reported, () => DeleteAsync(peer, kept))
                {
                    Kind = kind.Kind,
                    Llm = kind.Llm,
                    Address = kind.Address,
                    Work = new AgentWork(reply.Events)
                };
                string handle = await registry.AddAsync(entry);
                sessionId = null;
                return kind.KeptAnswer(entry with { Handle = handle }, reply);
            }

            return kind.Answer(reply);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return TimedOut(kind, timeout);
        }
        catch (HttpRequestException ex)
        {
            return Failed(kind, ex);
        }
        catch (Exception ex) when (IsUnreadable(ex))
        {
            return Unreadable(kind, ex);
        }
        finally
        {
            // Always, success or not, unless the chat kept it (F26), so a peer never keeps a child nobody will use; its
            // own idle timeout is the fallback.
            if (sessionId is not null) await DeleteAsync(peer, sessionId);
        }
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
            registry.Update(open.Handle, kept => kept with { Work = kept.Work.Then(reply.Events) });
            return kind.KeptAnswer(open, reply);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return TimedOut(kind, timeout);
        }
        catch (HttpRequestException ex)
        {
            return Failed(kind, ex);
        }
        catch (Exception ex) when (IsUnreadable(ex))
        {
            return Unreadable(kind, ex);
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
    private static string TimedOut(SubSessionKind kind, TimeSpan timeout)
    {
        var late = new SubSessionTimedOutHoles(kind.Label,
            timeout.TotalMinutes.ToString("0.##", CultureInfo.InvariantCulture));
        return MessageText.Format(SubSessionToolMessage.SubSessionTimedOut, late);
    }

    /// <summary>The answer for a peer that couldn't be reached.</summary>
    private static string Failed(SubSessionKind kind, HttpRequestException failure)
    {
        var failed = new SubSessionFailedHoles(kind.Label, failure.Message);
        return MessageText.Format(SubSessionToolMessage.SubSessionFailed, failed);
    }

    /// <summary>
    /// A peer that answers with something other than its API's JSON, which the model gets as an answer it can act
    /// on, not a crash.
    /// </summary>
    private static bool IsUnreadable(Exception failure) =>
        failure is JsonException or KeyNotFoundException or InvalidOperationException or FormatException;

    /// <summary>The answer for a reply that couldn't be read.</summary>
    private static string Unreadable(SubSessionKind kind, Exception failure)
    {
        var unreadable = new SubSessionUnreadableHoles(kind.Label, failure.Message);
        return MessageText.Format(SubSessionToolMessage.SubSessionUnreadable, unreadable);
    }

    /// <summary>Deletes a child on its peer; a peer that can't be reached is left to its own idle timeout.</summary>
    private async Task DeleteAsync(Uri peer, string sessionId)
    {
        try
        {
            using var delete = http.Request(HttpMethod.Delete,
                new Uri(peer, $"v1/sessions/{Uri.EscapeDataString(sessionId)}"), null);
            using var _ = await http.SendAsync(delete, CancellationToken.None);
        }
        catch (HttpRequestException)
        {
        }
    }
}
