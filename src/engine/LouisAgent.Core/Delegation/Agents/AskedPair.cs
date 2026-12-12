using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.Addresses;
using LouisAgent.Core.Delegation.Messages.Holes.Pairs;

namespace LouisAgent.Core.Delegation.Agents;

/// <summary>
/// The model and effort an ask names, read once: the pair an agent opens on, or the reason the model reads instead.
/// A lookup agent takes neither, since the host sets its models.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0117-one-address-for-every-agent-call.md">ADR 0117: one address for every agent call</seealso>
internal sealed record AskedPair(ModelPair? Pair, string? Refusal)
{
    /// <summary>A lookup agent's ask, which names no pair and is refused nothing for it.</summary>
    private static readonly AskedPair ForLookup = new(null, null);

    /// <summary>
    /// Reads the pair an ask of this address names. An agent on this host must be asked on one of its pairs, and a
    /// visitor's turn only on the default; an agent on another server gets the pair as given, for that server to answer.
    /// </summary>
    public static AskedPair Read(AgentAddress address, string? model, string? effort, ModelPairs pairs)
    {
        bool named = !string.IsNullOrWhiteSpace(model) || !string.IsNullOrWhiteSpace(effort);
        bool lookup = AgentAddresses.IsLookup(address);
        if (lookup && named)
        {
            var lookupAddress = new AddressHoles(address.ToString());
            return Refused(ModelPairToolMessage.PairOnlyForAgents, lookupAddress);
        }

        if (lookup) return ForLookup;
        if (string.IsNullOrWhiteSpace(model) || string.IsNullOrWhiteSpace(effort))
        {
            var unnamed = new AskNeedsPairHoles(address.ToString(), pairs.Text);
            return Refused(ModelPairToolMessage.AskNeedsPair, unnamed);
        }

        if (!ModelPair.TryParse(model, effort, out var pair) || pair is null)
        {
            var noEffort = new EffortUnknownHoles(effort.Trim(), ModelPair.Efforts);
            return Refused(ModelPairToolMessage.EffortUnknown, noEffort);
        }

        if (address.Peer is null && !pairs.TryResolve(pair, out _))
        {
            var notHere = new PairNotHereHoles(pair.Text, pairs.Text);
            return Refused(ModelPairToolMessage.PairNotHere, notHere);
        }

        if (TurnIdentity.Current is { IsVisitor: true } && !pairs.IsDefault(pair))
        {
            var offTheDefault = new PairNotForVisitorsHoles(pair.Text, pairs.Text);
            return Refused(ModelPairToolMessage.PairNotForVisitors, offTheDefault);
        }

        return new AskedPair(pair, null);
    }

    /// <summary>No pair, with the reason the model reads.</summary>
    private static AskedPair Refused(ModelPairToolMessage message, object holes) =>
        new(null, MessageText.Format(message, holes));
}
