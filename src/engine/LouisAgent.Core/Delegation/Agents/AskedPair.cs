using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.Addresses;
using LouisAgent.Core.Delegation.Messages.Holes.Pairs;

namespace LouisAgent.Core.Delegation.Agents;

/// <summary>
/// The model and effort an ask runs an agent on, read once: the pair the ask names, else the one the chat's kept
/// conversation with it runs on, else the one its own file names; or the reason the model reads instead. A lookup
/// agent takes none, since the host sets its models.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0117-one-address-for-every-agent-call.md">ADR 0117: one address for every agent call</seealso>
internal sealed record AskedPair(ModelPair? Pair, string? Refusal)
{
    /// <summary>
    /// An ask that sends no pair, so the asked host's own default runs, and is refused nothing for it.
    /// </summary>
    private static readonly AskedPair NoneSent = new(null, null);

    /// <summary>Whether the ask named the pair itself, rather than taking the agent's own.</summary>
    public bool Named { get; private init; }

    /// <summary>
    /// Reads the pair an ask of this address runs on, given the agent it reaches here, if any. A pair named for an
    /// agent on this host must be one of its pairs, and in a turn held to the default the default; an agent on another
    /// server gets the pair as given, for that server to answer; an address that reaches no agent is left to its own
    /// refusal.
    /// </summary>
    public static AskedPair Read(AgentAddress address, string? model, string? effort, ModelPairs pairs,
        ModelPair? kept, AddressedAgent? here)
    {
        bool modelNamed = !string.IsNullOrWhiteSpace(model), effortNamed = !string.IsNullOrWhiteSpace(effort);
        bool lookup = AgentAddresses.IsLookup(address);
        if (lookup && (modelNamed || effortNamed))
        {
            var lookupAddress = new AddressHoles(address.ToString());
            return Refused(ModelPairToolMessage.PairOnlyForAgents, lookupAddress);
        }

        if (lookup) return NoneSent;
        bool unnamed = !modelNamed && !effortNamed;
        if (unnamed && kept is not null) return new AskedPair(kept, null);
        if (unnamed && here is not null) return Own(address, pairs, AgentAddresses.PairOf(here));
        // No agent here: one on another server runs its own default, and one that reaches none gets its address's
        // refusal, so neither is refused for a pair.
        if (unnamed) return NoneSent;
        if (modelNamed != effortNamed)
        {
            var half = new HalfAPairHoles(address.ToString(), pairs.Text);
            return Refused(ModelPairToolMessage.HalfAPair, half);
        }

        if (!ModelPair.TryParse(model, effort, out var pair) || pair is null)
        {
            var noEffort = new EffortUnknownHoles(effort!.Trim(), ModelPair.Efforts);
            return Refused(ModelPairToolMessage.EffortUnknown, noEffort);
        }

        return Checked(address, pair, pairs) with { Named = true };
    }

    /// <summary>
    /// The pair a sequence's step runs on: the one the ask named, already read, else the one the step's own file
    /// names, on the same rules as one ask.
    /// </summary>
    public static AskedPair ForStep(AgentAddress address, ModelPair? named, ModelPairs pairs, ModelPair? file) =>
        named is not null ? new AskedPair(named, null) { Named = true } : Own(address, pairs, file);

    /// <summary>
    /// The pair an ask that names none runs on: none for an agent on another server, whose own default runs; else its
    /// file's, set aside in a visitor's turn, where the default runs, and refused off the default in any other held
    /// turn; and with no file pair, the reason.
    /// </summary>
    private static AskedPair Own(AgentAddress address, ModelPairs pairs, ModelPair? file)
    {
        if (address.Peer is not null) return NoneSent;
        if (file is null)
        {
            var unnamed = new AskNeedsPairHoles(address.ToString(), pairs.Text);
            return Refused(ModelPairToolMessage.AskNeedsPair, unnamed);
        }

        return TurnIdentity.Current is { IsVisitor: true } ? NoneSent : Checked(address, file, pairs);
    }

    /// <summary>
    /// The pair, once an agent on this host is known to run it and a turn held to the default asks only on it.
    /// </summary>
    private static AskedPair Checked(AgentAddress address, ModelPair pair, ModelPairs pairs)
    {
        if (address.Peer is null && !pairs.TryResolve(pair, out _))
        {
            var notHere = new PairNotHereHoles(pair.Text, pairs.Text);
            return Refused(ModelPairToolMessage.PairNotHere, notHere);
        }

        if (TurnIdentity.Current is { HeldToTheDefault: true } && !pairs.IsDefault(pair))
        {
            var offTheDefault = new PairHeldToTheDefaultHoles(pair.Text, pairs.Text);
            return Refused(ModelPairToolMessage.PairHeldToTheDefault, offTheDefault);
        }

        return new AskedPair(pair, null);
    }

    /// <summary>No pair, with the reason the model reads.</summary>
    private static AskedPair Refused(ModelPairToolMessage message, object holes) =>
        new(null, MessageText.Format(message, holes));
}
