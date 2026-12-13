using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.Addresses;
using LouisAgent.Core.Prompting;
using LouisAgent.Core.Prompting.Headers;
using LouisAgent.Core.Prompting.Roles;

namespace LouisAgent.Core.Delegation.Addresses;

/// <summary>
/// Finds who an address reaches on this instance: the identity's voice, or one of its subagents, named by the address
/// itself (<c>acme.cook</c>, ADR 0133), or, when a tool is handed, one of its lookup agents, by its address too
/// (<c>acme.lookup</c>), or says why it reaches no one; and the model and effort the file it opens names.
/// </summary>
/// <remarks>
/// It takes the identities this instance runs, not the catalogue: delegation sits below the agent in core's layers
/// (ADR 0010), and an identity's contract is in the shared abstractions, which every layer may read.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0117-one-address-for-every-agent-call.md">ADR 0117: one address for every agent call</seealso>
public static class AgentAddresses
{
    /// <summary>The agent the address reaches here, or the reason the model reads instead.</summary>
    /// <remarks>Guard clauses (Fowler), one per way it can fail, then the role's file.</remarks>
    public static AddressedAgent? Resolve(AgentAddress address, IReadOnlyList<IAgentIdentity> identities,
        out string? why)
    {
        var identity = identities.FirstOrDefault(i =>
            string.Equals(i.Name, address.Identity, StringComparison.OrdinalIgnoreCase));
        if (identity is null)
            return Refuse(SubSessionToolMessage.AddressUnknownIdentity, UnknownIdentity(address, identities), out why);
        if (address.Role is null && identity.DefaultVoice is { } voice)
            return Found(new AddressedAgent(address, AddressKind.Identity, voice), out why);
        if (address.Role is null)
        {
            var noVoice = new AddressNoVoiceHoles(address.Identity, RolesOf(identity));
            return Refuse(SubSessionToolMessage.AddressNoVoice, noVoice, out why);
        }

        // A subagent's name is its address, on the identity's own name: acme.cook (ADR 0133).
        string subagent = $"{identity.Name}.{address.Role}";
        if (KindOf(subagent) is { } kind) return Found(new AddressedAgent(address, kind, subagent), out why);
        var unknownRole = new AddressUnknownRoleHoles(address.Identity, address.Role, RolesOf(identity));
        return Refuse(SubSessionToolMessage.AddressUnknownRole, unknownRole, out why);
    }

    /// <summary>
    /// An address on another server: the server says whether it has the identity (its identities are read
    /// before a session is opened there), so here it is only named: its voice that server's to pick, a subagent by its
    /// address.
    /// </summary>
    public static AddressedAgent OnAnotherServer(AgentAddress address) => address.Role is null
        ? new AddressedAgent(address, AddressKind.Identity, null)
        : new AddressedAgent(address, AddressKind.Subagent, $"{address.Identity}.{address.Role}");

    /// <summary>
    /// The lookup agent an address reaches: <c>acme.lookup</c>, its function after the identity's name,
    /// at <c>agents/acme/lookups/lookup/voice.md</c>; or the reason, naming the identity's lookup agents by their
    /// addresses.
    /// </summary>
    /// <remarks>
    /// A handed tool says the address is a lookup agent's, so the same words never reach a subagent and a lookup
    /// agent both (Claude's pick Q1, of three: the file's name as the role, which leaks its prefix; a grammar of its
    /// own).
    /// </remarks>
    public static AddressedAgent? ResolveLookup(AgentAddress address, IReadOnlyList<IAgentIdentity> identities,
        out string? why)
    {
        var identity = identities.FirstOrDefault(i =>
            string.Equals(i.Name, address.Identity, StringComparison.OrdinalIgnoreCase));
        if (identity is null)
            return Refuse(SubSessionToolMessage.AddressUnknownIdentity, UnknownIdentity(address, identities), out why);
        if (IsLookup(address))
            return Found(new AddressedAgent(address, AddressKind.Lookup, LookupName(address)), out why);
        var unknownLookup = new AddressUnknownLookupHoles(address.Identity, address.Role ?? "", LookupsOf(identity));
        return Refuse(SubSessionToolMessage.AddressUnknownLookup, unknownLookup, out why);
    }

    /// <summary>The identity an address named that isn't here, with the ones that are, in order.</summary>
    private static AddressUnknownIdentityHoles UnknownIdentity(AgentAddress address,
        IReadOnlyList<IAgentIdentity> identities) =>
        new(address.Identity, string.Join(", ", identities.Select(i => i.Name).Order(StringComparer.Ordinal)));

    /// <summary>
    /// How a chain of asks names an agent: a voice by its identity's name, since an identity asked in any of
    /// its languages is the same agent; any other role by its file.
    /// </summary>
    public static string? ChainKeyOf(string? role, string? identity) =>
        role is null || RoleCatalog.LevelOf(role) == RoleLevel.Agent ? identity ?? role : role;

    /// <summary>The same, for the agent an address reaches here.</summary>
    public static string ChainKeyOf(AddressedAgent agent) =>
        agent.Kind == AddressKind.Identity ? agent.Address.Identity : agent.Role ?? agent.Address.Identity;

    /// <summary>
    /// The model and effort the agent's own file names, which an ask that names none runs it on; none for an agent on
    /// another server, whose voice that server picks, or a lookup agent, which runs on its host's models.
    /// </summary>
    public static ModelPair? PairOf(AddressedAgent agent) => agent switch
    {
        { Address.Peer: not null } => null,
        { Kind: AddressKind.Identity, Role: { } voice } => PairIn(RoleCatalog.FileName(voice, RoleLevel.Agent)),
        { Kind: AddressKind.Subagent, Role: { } subagent } =>
            PairIn(RoleCatalog.FileName(subagent, RoleLevel.Subagent)),
        _ => null
    };

    /// <summary>
    /// The agent an address reaches on this host; none for one on another server, or one that reaches none.
    /// </summary>
    public static AddressedAgent? ReachedHere(AgentAddress address, IReadOnlyList<IAgentIdentity> identities) =>
        address.Peer is null ? Resolve(address, identities, out _) : null;

    /// <summary>The pair a built-in prompt's header names, none when it names none.</summary>
    private static ModelPair? PairIn(string file) => PromptCatalog.Get(file)?.Header?.Pair;

    /// <summary>Whether the address names one of this instance's lookup agents.</summary>
    public static bool IsLookup(AgentAddress address) =>
        address is { Role: not null, Peer: null } &&
        RoleCatalog.Available(RoleLevel.Lookup).Contains(LookupName(address));

    /// <summary>A lookup agent's name: its address, its identity then its function (ADR 0133).</summary>
    private static string LookupName(AgentAddress address) => $"{address.Identity}.{address.Role}";

    /// <summary>
    /// One of this instance's subagents, by its address; a lookup agent's is no role to ask.
    /// </summary>
    private static AddressKind? KindOf(string subagent) =>
        RoleCatalog.Available(RoleLevel.Subagent).Contains(subagent) ? AddressKind.Subagent : null;

    /// <summary>The identity's subagents as the model writes them, <c>acme.cook</c>, or "(none)".</summary>
    private static string RolesOf(IAgentIdentity identity) =>
        Addresses(RoleLevel.Subagent, $"{identity.Name}.", identity.Name);

    /// <summary>The identity's lookup agents as the model writes them, <c>acme.lookup</c>, or "(none)".</summary>
    private static string LookupsOf(IAgentIdentity identity) =>
        Addresses(RoleLevel.Lookup, $"{identity.Name}.", identity.Name);

    /// <summary>The files of a level that start with a prefix, as addresses on the identity, or "(none)".</summary>
    private static string Addresses(RoleLevel level, string prefix, string identity)
    {
        var roles = RoleCatalog.Available(level)
            .Where(file => file.StartsWith(prefix, StringComparison.Ordinal))
            .Select(file => $"{identity}.{file[prefix.Length..]}")
            .Order(StringComparer.Ordinal)
            .ToList();
        return roles.Count == 0 ? "(none)" : string.Join(", ", roles);
    }

    /// <summary>The agent found, with no reason.</summary>
    private static AddressedAgent Found(AddressedAgent agent, out string? why)
    {
        why = null;
        return agent;
    }

    /// <summary>No agent, with the reason the model reads.</summary>
    private static AddressedAgent? Refuse(SubSessionToolMessage message, object values, out string? why)
    {
        why = MessageText.Format(message, values);
        return null;
    }
}
