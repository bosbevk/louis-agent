using LouisAgent.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Delegation.Addresses;
using System.Collections.Concurrent;
using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.Addresses;
using LouisAgent.Core.Delegation.Messages.Holes.Lookups;
using LouisAgent.Core.Delegation.Messages.Holes.Pairs;
using LouisAgent.Core.Delegation.SubSessions;
using LouisAgent.Core.Delegation.SubSessions.Peers;
using LouisAgent.Core.Delegation.SubSessions.Streams;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Delegation;

/// <summary>
/// What <c>AskAgent</c> does when the address is a lookup agent's: it hands the lookup agent one task and one of the
/// asker's own tools on a cheap model, so the page the lookup agent reads never enters the asker's context. Only its
/// short answer comes back; what it used goes to the turn's totals and the ledger.
/// </summary>
/// <remarks>
/// The limits are in code, not in the prompt, since a lookup agent can never do more than the agent that sent it: the
/// tool must be one the asker holds (<see cref="AgentTools"/>) and never one of <see cref="NeverHandedDown"/>; the
/// host's limits (<see cref="DelegationLimits"/>) cap the lookup agents across the whole tree of one user turn (one GPU
/// answers one request at a time) and stop each one after its own wait, inside the asker's.
/// The model is configuration: the role's list in <c>Agent:LookupLlms</c>, cheapest first; <c>stronger</c> asks for the
/// next one (a cascade, FrugalGPT) and can never name a model. It shares <c>AskAgent</c>'s path to the child
/// (<see cref="PeerSession"/>); the address was read and checked against the asker's <c>Calls</c> there.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0117-one-address-for-every-agent-call.md">ADR 0117: one address for every agent call</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0007-measure-every-request.md">ADR 0007: measure every request</seealso>
public sealed class LookupAsk
{
    /// <summary>A lookup agent's kind on the registry, beside <see cref="AskAgentTools.Kind"/>.</summary>
    public const string Kind = OpenSubSession.LookupKind;

    /// <summary>
    /// The model name in <c>Agent:LookupLlms</c> that means this instance's own (Haiku, when a role needs a stronger
    /// model).
    /// </summary>
    public const string InstanceLlm = "instance";

    /// <summary>The default role in <c>Agent:LookupLlms</c>.</summary>
    public const string AnyRole = "*";

    /// <summary>
    /// Tools a lookup agent never gets, whatever its asker holds: delegation (a lookup agent is the end of the
    /// tree) and the engine's self-extension (it runs one task with one tool; it doesn't use or make skills).
    /// </summary>
    public static readonly IReadOnlySet<string> NeverHandedDown = new HashSet<string>(StringComparer.Ordinal)
    {
        nameof(AskAgentTools.AskAgent),
        nameof(AgentWorkTools.ReadAgentWork),
        "ReloadSkills",
        "UseSkill",
        "CreateSkill"
    };

    private readonly PeerSession _session;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _llms;
    private readonly ModelPairs _pairs;
    private readonly DelegationLimits _limits;
    private readonly ConcurrentDictionary<string, int> _perTree = new(StringComparer.Ordinal);

    /// <summary>
    /// The lookup agents <c>AskAgent</c> asks on its own path, with this instance's models for them and the host's
    /// limits: how many one user turn may open, and how long each may run, inside the asker's own wait.
    /// </summary>
    internal LookupAsk(PeerSession session, IReadOnlyDictionary<string, IReadOnlyList<string>> llms,
        ModelPairs? pairs, DelegationLimits limits)
    {
        _session = session;
        _llms = llms;
        _pairs = pairs ?? ModelPairs.None;
        _limits = limits;
    }

    /// <summary>
    /// Hands the task and one of the asker's tools to the lookup agent, after the checks in code, and gives back its
    /// answer under a footer that names it.
    /// </summary>
    /// <remarks>
    /// Guard clauses (Fowler), one per check, in the order the model can fix them; then the lookup agent opens.
    /// </remarks>
    internal async Task<string> AskAsync(AddressedAgent lookup, string? tool, SendMessageRequest task, bool stronger,
        Uri peer, string server, CancellationToken cancellationToken)
    {
        string role = lookup.Role!;
        tool = tool?.Trim();
        if (string.IsNullOrEmpty(tool))
        {
            var named = new AddressHoles(lookup.Address.ToString());
            return MessageText.Format(SubSessionToolMessage.LookupNeedsTool, named);
        }

        if (NeverHandedDown.Contains(tool))
        {
            var neverHanded = new LookupToolNeverHandedDownHoles(tool);
            return MessageText.Format(SubSessionToolMessage.LookupToolNeverHandedDown, neverHanded);
        }

        var mine = AgentTools.Current;
        if (!mine.Contains(tool))
        {
            string held = mine.Count == 0 ? "(none)" : string.Join(", ", mine.Order());
            var notMine = new LookupToolNotMineHoles(tool, held);
            return MessageText.Format(SubSessionToolMessage.LookupToolNotMine, notMine);
        }

        if (ModelFor(role, stronger, out string? llm) is { } noModel) return noModel;
        // The profile's pair is what the peer opens on; the instance's own model sends none.
        ModelPair? pair = llm is null ? null : _pairs.PairOf(llm);
        if (OffTheDefault(lookup, pair) is { } offTheDefault) return offTheDefault;

        UsageScope? scope = UsageScope.Current;
        string? toolUseId = FunctionInvokingChatClient.CurrentContext?.CallContent.CallId;
        if (TakeSlot(scope) is { } limit) return limit;

        // One level below the asker; no toolsets: the API loads the one that builds the lookup agent's tool. A held
        // turn opens it held.
        var createBody = new CreateSessionRequest($"lookup:{role}", scope?.Tags.Run, scope?.Tags.Service,
            Depth: TurnDepth.Current + 1, Parent: CallSlots.ParentTag(scope), Location: UserPlace.Current?.Location,
            TimeZone: UserPlace.Current?.TimeZone, Model: pair?.Model, Effort: pair?.Effort.Wire(),
            Tool: tool, Role: role, Replay: SessionReplay.ForSubSession(),
            DefaultPairOnly: TurnIdentity.Current?.HeldToTheDefault ?? false);
        string model = llm ?? InstanceLlm;

        // The answer framed as the lookup agent's, and the footer after it, which names the lookup agent, never what
        // it used: those numbers differ on a replay.
        var source = new OutsideSource(OutsideSourceKind.AgentAnswer, lookup.Address.ToString());

        string Answer(SubSessionMessenger.SubSessionReply reply)
        {
            var answered = new LookupAnswerHoles(new OutsideText(source, reply.Text).Framed(), role, model, tool);
            return MessageText.Format(SubSessionToolMessage.LookupAnswer, answered);
        }

        var kind = new SubSessionKind(Kind, role, $"lookup:{role}", (_, reply) => Answer(reply), Answer, Llm: model);
        // Never kept: a chat keeps only a few children, and kept lookup agents would evict its subagents.
        return await _session.OpenAsync(peer, server, createBody, task, [tool], role, kind, toolUseId, scope,
            _limits.LookupTimeout, cancellationToken, keep: false);
    }

    /// <summary>
    /// Picks the lookup agent's model from <c>Agent:LookupLlms</c>: the role's own list, else the default one, cheapest
    /// first, and the next one when the asker wants a stronger model. No model means the instance's own.
    /// </summary>
    private string? ModelFor(string role, bool stronger, out string? llm)
    {
        llm = null;
        if (!_llms.TryGetValue(role, out var cascade) && !_llms.TryGetValue(AnyRole, out cascade))
        {
            var noModel = new LookupNoLlmHoles(role);
            return MessageText.Format(SubSessionToolMessage.LookupNoLlm, noModel);
        }

        int index = stronger ? 1 : 0;
        if (index >= cascade.Count)
        {
            var noStronger = new LookupNoStrongerHoles(role, string.Join(" > ", cascade));
            return MessageText.Format(SubSessionToolMessage.LookupNoStronger, noStronger);
        }

        llm = cascade[index] == InstanceLlm ? null : cascade[index];
        return null;
    }

    /// <summary>
    /// Why a turn held to the default may not ask this lookup agent: its model runs on another of the host's pairs.
    /// None when the turn isn't held, or the lookup agent runs on the default or the instance's own model.
    /// </summary>
    private string? OffTheDefault(AddressedAgent lookup, ModelPair? pair)
    {
        if (pair is null || TurnIdentity.Current is not { HeldToTheDefault: true } || _pairs.IsDefault(pair))
            return null;
        var runsOn = new AgentPairHoles(lookup.Address.ToString(), pair.Text);
        return MessageText.Format(ModelPairToolMessage.LookupHeldToTheDefault, runsOn);
    }

    /// <summary>
    /// Takes one of the user turn's lookup agent slots. Every agent under that turn counts against the same cap,
    /// because each one's turn carries the first turn as its parent.
    /// </summary>
    private string? TakeSlot(UsageScope? scope)
    {
        string tree = scope?.Tags.Parent ?? CallSlots.ParentTag(scope) ?? "(no turn)";
        if (_perTree.Count > 1000) _perTree.Clear();
        int cap = _limits.LookupsPerTurn;
        var full = new LookupLimitHoles(cap);
        return _perTree.AddOrUpdate(tree, 1, (_, n) => n + 1) <= cap
            ? null
            : MessageText.Format(SubSessionToolMessage.LookupLimit, full);
    }
}
