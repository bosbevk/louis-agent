using LouisAgent.Choices;
using LouisAgent.Core.Config.Choices;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Core.Sessions.Replay;

/// <summary>
/// What an eval session does with the web, and whether the model's answers replay too, for the flow a host set it
/// in. A host sets it only for a session that carries a run tag.
/// </summary>
/// <param name="Web">Whether the session records the web, replays it, or neither.</param>
/// <param name="Of">
/// The recorded trial this session writes or reads, resolved by the API when it opens; a sub-session is sent its
/// parent's, so one scenario's pages never mix with another's.
/// </param>
/// <param name="Model">Whether the model's answers replay too.</param>
public sealed record SessionReplay(WebReplayMode Web, string? Of, bool Model)
{
    private static readonly AsyncLocal<SessionReplay?> CurrentReplay = new();

    /// <summary>The replay settings of this flow, if a host set any.</summary>
    public static SessionReplay? Current => CurrentReplay.Value;

    /// <summary>Makes <paramref name="replay"/> this flow's until the result is disposed.</summary>
    public static IDisposable Use(SessionReplay? replay)
    {
        var previous = CurrentReplay.Value;
        CurrentReplay.Value = replay;
        return new Restore(previous);
    }

    /// <summary>
    /// The <c>replay</c> a session sends when it opens a sub-session, so the child records into, or replays from, the
    /// parent's own trial and never works out a key of its own; null when this flow has none.
    /// </summary>
    public static ReplayRequest? ForSubSession() =>
        Current is { } replay ? new ReplayRequest(replay.Web.Wire(), replay.Of, replay.Model) : null;

    /// <summary>Puts the flow's earlier settings back when a <see cref="Use"/> ends.</summary>
    private sealed class Restore(SessionReplay? previous) : IDisposable
    {
        /// <summary>The earlier settings are this flow's again.</summary>
        public void Dispose() => CurrentReplay.Value = previous;
    }
}
