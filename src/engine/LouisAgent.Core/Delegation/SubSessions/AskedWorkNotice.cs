using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.Work.Reading;
using LouisAgent.Core.Delegation.SubSessions.Peers;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Sessions.Replay.Store;
using LouisAgent.Core.Sessions.SubSessions;

namespace LouisAgent.Core.Delegation.SubSessions;

/// <summary>
/// Says, once, for a chat's next turn, which agents it asked someone else talked to since it last saw their work, such
/// as a visitor in the business's own window; the agent's words still come only through <c>ReadAgentWork</c>.
/// </summary>
/// <remarks>
/// Observer by polling at the turn's start: nothing pushes to the asker when the window moves, so each turn asks the
/// server how many times the agent was asked and compares it with what the chat saw. A note is a fact the model
/// weighs, so it reads the work only when it needs it, and a chat whose agents nobody else talked to pays nothing.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0031-orchestration-is-an-engine-function.md">ADR 0031: orchestration is an engine function</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0080-a-tool-when-it-improves-the-prompt.md">ADR 0080: a tool when it improves the prompt</seealso>
/// <param name="options">The instance's key and its peers' own, which a read sends.</param>
/// <param name="limits">The host's limits on asking, among them how long a server gets to give the work.</param>
/// <param name="http">The client a read goes through; the shared one when none is given.</param>
/// <param name="store">Where a turn's notes are recorded and played back, when the engine keeps recordings.</param>
internal sealed class AskedWorkNotice(
    AgentOptions options,
    DelegationLimits limits,
    HttpClient? http,
    ReplayStore? store)
{
    /// <summary>Asks an asked session's server for its whole work, within the host's wait for it.</summary>
    private readonly SessionWorkReader _server = new(new PeerHttp(http ?? PeerHttp.Shared, options.DefaultPeerApiKey,
        PeerHttp.KeysByPeer(options.AgentPeers, options.PeerKeys)), limits.PeerWorkTimeout);

    /// <summary>
    /// A note for each agent this chat asked whose work moved on without it; none outside a chat. A replay answers
    /// with the notes its live run gave this turn, and reads no server.
    /// </summary>
    public async Task<IReadOnlyList<string>> NotesAsync(int turn, CancellationToken cancellationToken = default)
    {
        var ask = ReplayAsk.Of(ReplayKind.AskedWork, new TurnKey(turn));
        if (store is not null && PlayingBack() is { } played)
            return await PlayedBackAsync(store, played, ask, cancellationToken);

        var notes = await ReadAsync(cancellationToken);
        // Only a turn that was told something is kept: a replay that finds none tells nothing, as the live turn did.
        // Only the session a person talks to keeps them: a child shares its parent's trial and turn numbers, and is
        // never run on a replay, since its parent's ask is played back whole.
        if (notes.Count > 0 && TurnDepth.Current == 0 && store is not null &&
            ReplayTrial.Current is { Mode: WebReplayMode.Record } trial)
            await store.SaveAnswerAsync(trial.Of, ask, notes, cancellationToken);
        return notes;
    }

    /// <summary>
    /// The trial this turn's notes come back from, or none when the servers are read: only when the model is replayed
    /// too, since then the asks themselves were played back and no asked session is kept.
    /// </summary>
    private static string? PlayingBack() => ReplayTrial.PlayingBackTheModel?.Of;

    /// <summary>The notes the live run gave this turn, or none when it gave none.</summary>
    private static async Task<IReadOnlyList<string>> PlayedBackAsync(ReplayStore recordings, string trial,
        ReplayAsk ask, CancellationToken cancellationToken)
    {
        if (await recordings.FindAsync<List<string>>(trial, ask, cancellationToken) is not { } found) return [];
        return found.OrThrow(error => new InvalidOperationException(error));
    }

    /// <summary>A note for each asked agent whose server says it was asked more than this chat has seen.</summary>
    private async Task<IReadOnlyList<string>> ReadAsync(CancellationToken cancellationToken)
    {
        if (SubSessionRegistry.Current is not { } kept) return [];

        // The asked agents are read together, so one slow server holds back none of the others; the notes keep the
        // chat's order, so a recording of them stays the same.
        var asked = kept.Open.Where(open => open is { Kind: OpenSubSession.AgentKind, Address: not null }).ToList();
        var works = await Task.WhenAll(asked.Select(open => _server.ReadAsync(open, cancellationToken)));

        var notes = new List<string>();
        foreach (var (open, steps) in asked.Zip(works))
        {
            // A server that can't say, still answering or gone, leaves the model with what it knows.
            if (steps is null) continue;
            int asks = AgentWork.AsksIn(steps);
            if (asks <= open.SeenAsks) continue;

            // Told once: the chat now counts these asks as seen, whether or not the model reads them.
            kept.Update(open.Handle, seen => seen with { SeenAsks = asks });
            var moved = new AgentWorkMovedHoles(open.Address!.ToString());
            notes.Add(MessageText.Format(SubSessionToolMessage.AgentWorkMovedNote, moved));
        }

        return notes;
    }

    /// <summary>A turn's notes as the recording keys them: by the person's turn in the chat.</summary>
    private sealed record TurnKey(int Turn);
}
