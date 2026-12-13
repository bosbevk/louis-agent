using System.Globalization;
using LouisAgent.Core.Delegation.Messages.Holes.Addresses;
using System.ComponentModel;
using LouisAgent.Abstractions.Measures;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Delegation.Addresses.Peers;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Sequences;
using LouisAgent.Core.Delegation.SubSessions;
using LouisAgent.Core.Delegation.SubSessions.Peers;
using LouisAgent.Core.Delegation.SubSessions.Streams;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Usage.Records;
using LouisAgent.Core.Usage.Sinks;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Delegation.Agents;

/// <summary>
/// The <c>agents</c> toolset: asks another agent by its address, an identity in its own voice
/// (<c>acme</c>) or one of its roles (<c>acme.cook</c>), and gives back its answer under a line that names it.
/// </summary>
/// <remarks>
/// Every check is in code, before anything is sent: the address is read once (<see cref="AgentAddress"/>), the asker
/// must name it in its <c>Calls</c> (<see cref="AgentCalls"/>), and it must reach an agent here
/// (<see cref="AgentAddresses"/>). The child opens one level down, or carries on (<see cref="AgentConversations"/>),
/// on the same path as a subagent (<see cref="PeerSession"/>): the peer's key, the host's limit of asks a turn, the
/// timeout, the roll-up and the live events. A lookup agent's address takes one of the asker's tools and goes to
/// <see cref="LookupAsk"/>, on its own limits, so one tool serves every call an agent makes. The first step of one of
/// the asker's sequences runs the whole sequence through <see cref="SequenceRunner"/>, for one ask; a later step is
/// refused (<see cref="IdentitySequences"/>).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0117-one-address-for-every-agent-call.md">ADR 0117: one address for every agent call</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0031-orchestration-is-an-engine-function.md">ADR 0031: orchestration is an engine function</seealso>
public sealed class AskAgentTools(
    IReadOnlyDictionary<string, Uri> peers,
    IReadOnlyList<IAgentIdentity> identities,
    string? apiKey,
    DelegationLimits limits,
    HttpClient? http = null,
    TimeProvider? time = null,
    IUsageSink? usageSink = null,
    IReadOnlyDictionary<string, string>? peerKeys = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? lookupLlms = null,
    ModelPairs? pairs = null) : IToolDescriptionValues
{
    /// <summary>An asked agent's kind on the registry.</summary>
    public const string Kind = OpenSubSession.AgentKind;

    /// <summary>
    /// The limits <c>AskAgent</c>'s description tells the model, the host's own, and the effort words it may name.
    /// </summary>
    IReadOnlyDictionary<string, string> IToolDescriptionValues.DescriptionValues => new Dictionary<string, string>
    {
        ["AsksPerTurn"] = limits.AsksPerTurn.ToString(CultureInfo.InvariantCulture),
        ["PeerWait"] = new Duration(limits.PeerTimeout).Text,
        ["LookupsPerTurn"] = limits.LookupsPerTurn.ToString(CultureInfo.InvariantCulture),
        ["LookupWait"] = new Duration(limits.LookupTimeout).Text,
        ["Efforts"] = ModelPair.Efforts
    };

    /// <summary>The asks one turn may make; outside a turn (an MCP call), the most a minute may.</summary>
    private readonly CallSlots _slots = new(limits.AsksPerTurn, CallSlots.NoTurnWindow, time ?? TimeProvider.System);

    /// <summary>The conversation with an asked agent, new or kept, on the host's wait for a peer.</summary>
    private readonly AgentConversations _conversations =
        new(SessionOf(http, apiKey, usageSink, time, peers, peerKeys), limits.PeerTimeout);

    /// <summary>Reads a kept agent's whole work from its server, after this chat's own ask.</summary>
    private readonly SessionWorkReader _work = new(new PeerHttp(http ?? PeerHttp.Shared, apiKey,
        PeerHttp.KeysByPeer(peers, peerKeys ?? new Dictionary<string, string>())), limits.PeerWorkTimeout);

    /// <summary>
    /// A lookup agent's address goes here, on a path built the same way, with this instance's models for
    /// lookup agents.
    /// </summary>
    private readonly LookupAsk _lookups = new(SessionOf(http, apiKey, usageSink, time, peers, peerKeys),
        lookupLlms ?? new Dictionary<string, IReadOnlyList<string>>(), pairs, limits);

    /// <summary>
    /// The address that starts one of the asker's sequences goes here, on the same peers, keys, clock and limits.
    /// </summary>
    private readonly SequenceRunner _sequences = new(peers, identities, apiKey,
        limits, http, time, usageSink, peerKeys, pairs);

    /// <summary>The name this instance goes by among its peers, when the host names more than one.</summary>
    public const string Self = "self";

    /// <summary>Another server's identities, read with its key before an address on it is asked.</summary>
    private readonly PeerIdentities _identities = new(
        new PeerHttp(http ?? PeerHttp.Shared, apiKey,
            PeerHttp.KeysByPeer(peers, peerKeys ?? new Dictionary<string, string>())),
        time ?? TimeProvider.System);

    /// <summary>
    /// The toolset as the engine builds it, from the instance's peers, their keys and its identities.
    /// </summary>
    public AskAgentTools(AgentOptions options, IReadOnlyList<IAgentIdentity> identities, DelegationLimits limits,
        IUsageSink? usageSink = null, ModelPairs? pairs = null)
        : this(options.AgentPeers, identities, options.DefaultPeerApiKey, limits: limits, usageSink: usageSink,
            peerKeys: options.PeerKeys, lookupLlms: options.LookupLlms, pairs: pairs)
    {
    }

    /// <summary>The path to a child: the key for each server, the ledger for the roll-up, the clock.</summary>
    private static PeerSession SessionOf(HttpClient? http, string? apiKey, IUsageSink? usageSink, TimeProvider? time,
        IReadOnlyDictionary<string, Uri> peers, IReadOnlyDictionary<string, string>? peerKeys) =>
        PeerSession.For(http ?? PeerHttp.Shared, apiKey, usageSink, time ?? TimeProvider.System,
            PeerHttp.KeysByPeer(peers, peerKeys ?? new Dictionary<string, string>()));

    /// <summary>
    /// Asks the agent at an address and gives back its answer. Asking changes nothing itself, so it isn't destructive:
    /// the asked agent runs in a session of its own, under its own host's policy, and a visitor's ask stays a
    /// visitor's there, so it can't win the asked agent anything the visitor couldn't approve.
    /// </summary>
    [Description("""
                 Asks another agent by its address and waits for its answer: an agent in its own voice ("acme") or one of its subagents ("acme.cook"), on another server after its name ("partner:acme"), only one the agents guide lists. It sees your message and the files you name, never this conversation; asked again in this chat, it carries on the conversation you have with it. An agent runs on the model and effort its own file names; name model and effort only to run it on another pair than that, the effort one of {Efforts}, and this server refuses a pair it doesn't run. At most {AsksPerTurn} asks per turn, {PeerWait} each. A lookup agent's address ("acme.lookup") also takes one of your own tools, and answers once: at most {LookupsPerTurn} a user turn, {LookupWait} each.
                 """)]
    [ToolEffect(Destructive = false, Idempotent = false, OpenWorld = true)]
    public async Task<string> AskAgent(
        [Description("Who answers: the agent's address, as the agents guide lists it.")]
        string address,
        [Description("""
                     The question or task, self-contained: the agent sees none of this conversation, only what you asked it before.
                     """)]
        string message,
        [Description("""
                     Only for an agent's address, never a lookup agent's, and only to run the agent on another pair than its file names: the model word of that pair, given with effort.
                     """)]
        string? model = null,
        [Description("""
                     Only with model: the effort word of that pair, such as "low".
                     """)]
        string? effort = null,
        [Description("Names of files the user attached in this conversation that the agent needs.")]
        string[]? attachments = null,
        [Description("""
                     Only for a lookup agent's address: the one tool of yours it uses, e.g. "FetchUrl" (never a delegation or skills tool), as your voice says.
                     """)]
        string? tool = null,
        [Description("""
                     Only for a lookup agent's address: true to run the same task on the next, stronger model in its list, when the first answer failed your check. Once per task; false the first time.
                     """)]
        bool stronger = false,
        CancellationToken cancellationToken = default)
    {
        // The address is read once, and the pair it runs on right after, before a sequence or a lookup is taken: the
        // one named, else the kept conversation's, else the agent's own file's.
        if (!AgentAddress.TryParse(address, out var parsed))
            return Named(SubSessionToolMessage.AddressInvalid, address);
        var asked = AskedPair.Read(parsed, model, effort, pairs ?? ModelPairs.None,
            AgentConversations.KeptPair(parsed), AgentAddresses.ReachedHere(parsed, identities));
        if (asked.Refusal is { } wrongPair) return wrongPair;

        // A sequence runs every step on a pair the ask named, else each step on its own file's.
        bool extras = !string.IsNullOrWhiteSpace(tool) || stronger;
        var sequencePair = asked.Named ? asked.Pair : null;
        if (await SequenceAsync(parsed, message, sequencePair, attachments, extras, cancellationToken) is { } sequenced)
            return sequenced;
        if (Reach(parsed, address, tool, out string? refusal) is not { } agent) return refusal!;
        if (AgentAsks.OutOfBounds(agent, TurnChain.Current, limits.MaxDepth) is { } bound) return bound;
        if (ForwardedAttachments.Take(attachments, out var forwarded) is { } unknownAttachment)
            return unknownAttachment;
        string? server = AgentAsks.ServerOf(agent.Address, peers);
        if (PeerHttp.ResolvePeer(peers, server, out Uri peer, out string name) is { } noPeer) return noPeer;
        if (agent.Address.Peer is not null &&
            await _identities.RefusalAsync(name, peer, agent.Address.Identity, cancellationToken) is { } notThere)
            return notThere;
        // A lookup agent answers once, on its own limits: it never takes one of the turn's three asks, nor is it kept.
        if (agent.Kind == AddressKind.Lookup)
            return await _lookups.AskAsync(agent, tool, AgentAsks.MessageFor(agent, message, forwarded), stronger,
                peer, name, cancellationToken);

        // The call that asked goes with it, so a host can show the agent's work under it.
        var ask = new AgentConversations.Ask(agent, asked.Pair, AgentAsks.MessageFor(agent, message, forwarded),
            UsageScope.Current, FunctionInvokingChatClient.CurrentContext?.CallContent.CallId,
            Asker()?.RelaysAnswersWhole == true);
        if (AgentConversations.KeptOnAnotherPair(ask, pairs ?? ModelPairs.None) is { } otherPair) return otherPair;
        if (_slots.Take(ask.Scope, out string? parent) is { } limit) return limit;
        string answer = await _conversations.AskAsync(ask, peer, name, parent, cancellationToken);

        await SeeAllAsksAsync(agent.Address, cancellationToken);
        return answer;
    }

    /// <summary>
    /// Counts as seen every ask the kept agent's server holds after this chat's own, the engine's own notices to it
    /// among them, so only a later write in its window is told; a server that can't say leaves the count as it is.
    /// </summary>
    private async Task SeeAllAsksAsync(AgentAddress address, CancellationToken cancellationToken)
    {
        if (SubSessionRegistry.Current is not { } kept || AgentLine.Pick(kept, address) is not { } open) return;
        if (await _work.ReadAsync(open, cancellationToken) is not { } steps) return;

        int asks = AgentWork.AsksIn(steps);
        kept.Update(open.Handle, seen => seen with { SeenAsks = Math.Max(seen.SeenAsks, asks) });
    }

    /// <summary>
    /// An ask of an address in one of the asker's sequences: the first step runs the whole sequence, for one of the
    /// turn's asks, and a later step is refused. Nothing for an address in no sequence, which is asked as one agent.
    /// </summary>
    /// <remarks>
    /// Guard clauses (Fowler): an asker, the sequence's rules, the files, the turn's ask.
    /// </remarks>
    private async Task<string?> SequenceAsync(AgentAddress parsed, string message, ModelPair? pair,
        string[]? attachments, bool extras, CancellationToken cancellationToken)
    {
        if (Asker() is not { } asker) return null;
        var sequences = IdentitySequences.Of(asker);
        if (sequences.AskRefusal(parsed, extras) is { } refused) return refused;
        if (sequences.StartedBy(parsed) is not { } sequence) return null;
        if (ForwardedAttachments.Take(attachments, out var forwarded) is { } unknown) return unknown;
        if (_slots.Take(UsageScope.Current, out _) is { } limit) return limit;
        return await _sequences.RunAsync(sequence, message, pair, cancellationToken, forwarded);
    }

    /// <summary>
    /// The agent an address reaches for this asker, a lookup agent when the address names one here, or the
    /// reason the model reads instead.
    /// </summary>
    /// <remarks>
    /// Guard clauses (Fowler), one per check, in the order the model can fix them. A tool says the ask is for a
    /// lookup agent, so a tool with a server is refused before the server is named in <c>Calls</c>: a lookup agent
    /// runs here.
    /// </remarks>
    private AddressedAgent? Reach(AgentAddress parsed, string address, string? tool, out string? refusal)
    {
        refusal = null;
        bool withTool = !string.IsNullOrWhiteSpace(tool);
        if (withTool && parsed.Peer is not null)
            return Refuse(SubSessionToolMessage.LookupOnAnotherServer, address, out refusal);
        if (Asker() is not { } asker)
        {
            refusal = MessageText.Format(SubSessionToolMessage.AskerNone);
            return null;
        }

        if (!AgentCalls.Allows(asker, parsed, out refusal)) return null;
        // An address on another server is that server's to answer for: its identities are read before it is asked.
        if (parsed.Peer is not null) return AgentAddresses.OnAnotherServer(parsed);
        if (AgentAddresses.IsLookup(parsed)) return AgentAddresses.ResolveLookup(parsed, identities, out refusal);
        if (withTool) return Refuse(SubSessionToolMessage.ToolOnlyForLookup, address, out refusal);
        return AgentAddresses.Resolve(parsed, identities, out refusal);
    }

    /// <summary>No agent, with the reason naming the address as the model wrote it.</summary>
    private static AddressedAgent? Refuse(SubSessionToolMessage message, string address, out string? refusal)
    {
        refusal = Named(message, address);
        return null;
    }

    /// <summary>The reason, naming the address as the model wrote it.</summary>
    private static string Named(SubSessionToolMessage message, string address)
    {
        var named = new AddressHoles(address);
        return MessageText.Format(message, named);
    }

    /// <summary>The identity the running turn speaks for, if this instance runs it.</summary>
    private IAgentIdentity? Asker() => AgentAsks.AskerOf(identities);
}
