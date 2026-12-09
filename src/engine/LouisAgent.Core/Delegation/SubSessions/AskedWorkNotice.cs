using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.Work.Reading;
using LouisAgent.Core.Delegation.SubSessions.Peers;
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
internal sealed class AskedWorkNotice(AgentOptions options, DelegationLimits limits, HttpClient? http)
{
    /// <summary>Asks an asked session's server for its whole work, within the host's wait for it.</summary>
    private readonly SessionWorkReader _server = new(new PeerHttp(http ?? PeerHttp.Shared, options.DefaultPeerApiKey,
        PeerHttp.KeysByPeer(options.AgentPeers, options.PeerKeys)), limits.PeerWorkTimeout);

    /// <summary>A note for each agent this chat asked whose work moved on without it; none outside a chat.</summary>
    public async Task<IReadOnlyList<string>> NotesAsync(CancellationToken cancellationToken = default)
    {
        if (SubSessionRegistry.Current is not { } kept) return [];

        var notes = new List<string>();
        foreach (var open in kept.Open.Where(open => open is { Kind: OpenSubSession.AgentKind, Address: not null }))
        {
            // A server that can't say, still answering or gone, leaves the model with what it knows.
            if (await _server.ReadAsync(open, cancellationToken) is not { } steps) continue;
            int asks = AgentWork.AsksIn(steps);
            if (asks <= open.SeenAsks) continue;

            // Told once: the chat now counts these asks as seen, whether or not the model reads them.
            kept.Update(open.Handle, seen => seen with { SeenAsks = asks });
            var moved = new AgentWorkMovedHoles(open.Address!.ToString());
            notes.Add(MessageText.Format(SubSessionToolMessage.AgentWorkMovedNote, moved));
        }

        return notes;
    }
}
