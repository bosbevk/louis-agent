using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.Addresses;
using LouisAgent.Core.Delegation.Messages.Holes.Asks;
using LouisAgent.Core.Delegation.Messages.Holes.Pairs;
using LouisAgent.Core.Delegation.SubSessions;
using LouisAgent.Core.Delegation.SubSessions.Peers;
using LouisAgent.Core.Delegation.SubSessions.Streams;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.Core.Usage.Records;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Delegation;

/// <summary>
/// Opens or carries on the chat's conversation with an asked agent, and writes its answer back under the line that
/// names who gave it.
/// </summary>
/// <remarks>
/// Extract Class (Fowler): <see cref="AskAgentTools"/> keeps every check before an ask, and the conversation itself, a
/// new one or the one this chat kept, lives here, so the tool stays small enough to read as its checks.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0117-one-address-for-every-agent-call.md">ADR 0117: one address for every agent call</seealso>
internal sealed class AgentConversations(PeerSession session, TimeSpan timeout)
{
    /// <summary>
    /// The pair this chat's kept conversation with the agent at this address was opened on; none when the chat keeps
    /// none, or it opened naming none.
    /// </summary>
    public static ModelPair? KeptPair(AgentAddress address) =>
        SubSessionRegistry.Current is { } kept && AgentLine.Pick(kept, address) is { } open ? open.Pair : null;

    /// <summary>
    /// Why an ask can't go on the conversation this chat kept with the agent: that conversation runs on the pair it
    /// was opened on, or on its server's default when it opened naming none, and the ask names another. Nothing when
    /// the chat keeps none, or the ask stays on that pair.
    /// </summary>
    public static string? KeptOnAnotherPair(Ask ask, ModelPairs pairs)
    {
        if (SubSessionRegistry.Current is not { } kept || AgentLine.Pick(kept, ask.Agent.Address) is not { } open)
            return null;
        if (open.Pair is { } own && own != ask.Pair)
        {
            var keptOn = new KeptOnAnotherPairHoles(ask.Agent.Address.ToString(), own.Text);
            return MessageText.Format(ModelPairToolMessage.KeptOnAnotherPair, keptOn);
        }

        // Opened naming none, it runs on its server's default; only an agent here knows which pair that is.
        if (open.Pair is not null || ask.Pair is null) return null;
        if (ask.Agent.Address.Peer is null && pairs.IsDefault(ask.Pair)) return null;

        var onTheDefault = new AddressHoles(ask.Agent.Address.ToString());
        return MessageText.Format(ModelPairToolMessage.KeptOnTheDefault, onTheDefault);
    }

    /// <summary>
    /// Asks the agent and gives back its answer: on the conversation this chat already has with it, else a new one.
    /// </summary>
    public Task<string> AskAsync(Ask ask, Uri peer, string name, string? parent, CancellationToken cancellationToken)
    {
        if (SubSessionRegistry.Current is not { } kept || AgentLine.Pick(kept, ask.Agent.Address) is not { } open)
            return StartAsync(ask, peer, name, parent, SubSessionToolMessage.AgentAnswer, cancellationToken);

        // Asked before in this chat: the message goes on that conversation, and one the peer dropped starts again.
        return session.ContinueAsync(kept, open, ask.Message,
            KindOf(ask, SubSessionToolMessage.AgentAnswer), ask.ToolUseId, ask.Scope, timeout,
            cancellationToken,
            () => StartAsync(ask, peer, name, parent, SubSessionToolMessage.AgentAnswerAnew, cancellationToken));
    }

    /// <summary>
    /// Opens a new conversation with the agent, one level down, as the identity in the role resolved: no toolsets
    /// sent, so a voice loads its own packs.
    /// </summary>
    private Task<string> StartAsync(Ask ask, Uri peer, string name, string? parent, SubSessionToolMessage footer,
        CancellationToken cancellationToken)
    {
        var opening = AgentAsks.Opening(ask.Agent, ask.Scope, parent, ask.Pair);
        return session.OpenAsync(peer, name, opening, ask.Message, [], ask.Agent.Role, KindOf(ask, footer),
            ask.ToolUseId, ask.Scope, timeout, cancellationToken);
    }

    /// <summary>How the path names an asked agent and writes its answer, under the line given.</summary>
    private static SubSessionKind KindOf(Ask ask, SubSessionToolMessage footer)
    {
        string label = ask.Agent.Address.ToString();
        return new SubSessionKind(AskAgentTools.Kind, label, $"agent:{label}",
            (_, reply) => Answered(ask, footer, label, reply),
            reply => Answered(ask, footer, label, reply), Address: ask.Agent.Address, Pair: ask.Pair);
    }

    /// <summary>
    /// The answer, and for an asker that relays answers whole, the end of the turn, so its model isn't asked to write
    /// the answer out again (ADR 0079). An empty answer stays with the model, which says what to do about it.
    /// </summary>
    private static string Answered(Ask ask, SubSessionToolMessage footer, string address,
        SubSessionMessenger.SubSessionReply reply)
    {
        if (ask.Relays && !string.IsNullOrWhiteSpace(reply.Text) &&
            FunctionInvokingChatClient.CurrentContext is { } call)
            call.Terminate = true;
        return Answer(footer, address, reply);
    }

    /// <summary>
    /// The answer framed as the agent's, under the line that names who gave it and what this reply did; never what it
    /// used.
    /// </summary>
    private static string Answer(SubSessionToolMessage footer, string address,
        SubSessionMessenger.SubSessionReply reply)
    {
        string framed = new OutsideText(new OutsideSource(OutsideSourceKind.AgentAnswer, address), reply.Text).Framed();
        var answered = new AgentAnswerHoles(framed, address, DidLine.Of(new AgentWork(reply.Events).Calls()));
        return MessageText.Format(footer, answered);
    }

    /// <summary>
    /// One ask as it was checked: who answers, on which pair, what is sent, the turn it belongs to, and whether the
    /// asker relays the answer whole.
    /// </summary>
    internal sealed record Ask(
        AddressedAgent Agent,
        ModelPair? Pair,
        SendMessageRequest Message,
        UsageScope? Scope,
        string? ToolUseId,
        bool Relays);
}
