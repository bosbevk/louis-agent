using System.ComponentModel;
using System.Globalization;
using LouisAgent.Abstractions.Guardrails.Frames;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tools;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Delegation.Addresses;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.Addresses;
using LouisAgent.Core.Delegation.Messages.Holes.Work.Reading;
using LouisAgent.Core.Delegation.Messages.Holes.Work.Steps;
using LouisAgent.Core.Delegation.SubSessions;
using LouisAgent.Core.Delegation.SubSessions.Peers;
using LouisAgent.Core.Sessions.SubSessions;

namespace LouisAgent.Core.Delegation.Agents;

/// <summary>
/// Part of the <c>agents</c> toolset: reads back what an agent asked in this chat did, step by step, so the asker can
/// say what happened and why when the line under an answer isn't enough.
/// </summary>
/// <remarks>
/// Only a conversation this chat keeps can be read, so who may ask whom was settled when it was asked. The text is
/// held to the toolsets' usual cap with the oldest part cut: what is asked about is mostly the latest work, and the
/// result stays in the asker's history for every later turn.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0005-guard-the-context.md">ADR 0005: guard the context</seealso>
/// <param name="limits">
/// The host's limits on reading: the most it gives back, the latest part kept, and how long the server gets.
/// </param>
/// <param name="apiKey">The key this host sends a peer that has none of its own.</param>
/// <param name="http">The client a read goes through; the shared one when none is given.</param>
/// <param name="peerKeys">Each peer's own key, by its address.</param>
public sealed class AgentWorkTools(
    DelegationLimits limits,
    string? apiKey = null,
    HttpClient? http = null,
    IReadOnlyDictionary<Uri, string>? peerKeys = null) : IToolDescriptionValues
{
    /// <summary>The length <c>ReadAgentWork</c>'s description tells the model, the host's own.</summary>
    IReadOnlyDictionary<string, string> IToolDescriptionValues.DescriptionValues => new Dictionary<string, string>
    {
        ["ReadAgentWorkCharacters"] = limits.ReadAgentWorkCharacters.ToString("N0", CultureInfo.InvariantCulture)
    };

    /// <summary>
    /// The toolset as the engine builds it, from the instance's key, its peers' own and the host's limits.
    /// </summary>
    public AgentWorkTools(AgentOptions options, DelegationLimits limits)
        : this(limits, options.DefaultPeerApiKey,
            peerKeys: PeerHttp.KeysByPeer(options.AgentPeers, options.PeerKeys))
    {
    }

    /// <summary>Asks the asked session's server for its whole work, within the host's wait for it.</summary>
    private readonly SessionWorkReader _server = new(new PeerHttp(http ?? PeerHttp.Shared, apiKey, peerKeys),
        limits.PeerWorkTimeout);

    /// <summary>The most one read gives back, in characters.</summary>
    private int MaxCharacters => limits.ReadAgentWorkCharacters;

    /// <summary>
    /// What the agent at an address did, as text, without its thinking: its whole session as its server tells it, so
    /// a visitor's turns in its window count too; what streamed through this chat when the server can't say.
    /// </summary>
    /// <remarks>Guard clauses (Fowler), one per reason there is nothing to read.</remarks>
    [Description("""
                 Reads what an agent you asked in this chat did, step by step: what it was asked, also by the visitor in its own window, what it said, each tool it called with what it sent, and what came back, without its thinking. The latest {ReadAgentWorkCharacters} characters when it is longer.
                 """)]
    [ToolEffect(ReadOnly = true, Idempotent = true, OpenWorld = true)]
    public async Task<string> ReadAgentWork(
        [Description("The address you asked it at, as in AskAgent.")]
        string address)
    {
        var invalid = new AddressHoles(address);
        if (!AgentAddress.TryParse(address, out var parsed))
            return MessageText.Format(SubSessionToolMessage.AddressInvalid, invalid);
        if (SubSessionRegistry.Current is not { } kept || Asked(kept) is not { Count: > 0 } asked)
            return MessageText.Format(SubSessionToolMessage.AgentWorkNoneAsked);
        var notAsked = new AgentWorkNotAskedHoles(parsed.ToString(), string.Join(", ", asked));
        if (AgentLine.Pick(kept, parsed) is not { } open)
            return MessageText.Format(SubSessionToolMessage.AgentWorkNotAsked, notAsked);

        var server = await _server.ReadAsync(open);
        // What the server gave is now what this chat has seen of it.
        if (server is not null) kept.Update(open.Handle, seen => seen with { SeenAsks = AgentWork.AsksIn(server) });

        var steps = server ?? open.Work.Steps();
        return Latest(new OutsideSource(OutsideSourceKind.AgentAnswer, parsed.ToString()), Retell(steps));
    }

    /// <summary>The addresses this chat has asked, oldest first.</summary>
    private static List<string> Asked(SubSessionRegistry kept) =>
    [
        .. kept.Open.Where(open => open is { Kind: OpenSubSession.AgentKind, Address: not null })
            .Select(open => open.Address!.ToString())
    ];

    /// <summary>The steps as lines, each answer numbered from the first.</summary>
    private static string Retell(IReadOnlyList<AgentWork.Step> steps)
    {
        var lines = new List<string>();
        int answer = 0;
        foreach (var step in steps)
        {
            if (step.Kind != AgentWork.StepKind.Began)
            {
                lines.Add(Line(step));
                continue;
            }

            var began = new AgentWorkBeganHoles(++answer);
            lines.Add(MessageText.Format(SubSessionToolMessage.AgentWorkBegan, began));
        }

        return string.Join("\n", lines);
    }

    /// <summary>One step as a line.</summary>
    /// <remarks>A switch on the shape (ADR 0051), one arm per kind of step.</remarks>
    private static string Line(AgentWork.Step step)
    {
        // Each kind's record, then the one that fits the step; a tool with no name reads as "?".
        var asked = new AgentWorkAskedHoles(step.Text);
        var said = new AgentWorkSaidHoles(step.Text);
        var called = new AgentWorkCalledHoles(step.Tool, step.Text);
        var failed = new AgentWorkFailedHoles(step.Tool ?? "?", step.Text);
        var returned = new AgentWorkReturnedHoles(step.Tool ?? "?", step.Text);
        return step switch
        {
            { Kind: AgentWork.StepKind.Asked } => MessageText.Format(SubSessionToolMessage.AgentWorkAsked, asked),
            { Kind: AgentWork.StepKind.Said } => MessageText.Format(SubSessionToolMessage.AgentWorkSaid, said),
            { Kind: AgentWork.StepKind.Called } => MessageText.Format(SubSessionToolMessage.AgentWorkCalled, called),
            { Failed: true } => MessageText.Format(SubSessionToolMessage.AgentWorkFailed, failed),
            _ => MessageText.Format(SubSessionToolMessage.AgentWorkReturned, returned)
        };
    }

    /// <summary>
    /// The work framed as the agent's, whole, or its latest part under a line that says how much was cut, which is
    /// ours and so stands before the frame.
    /// </summary>
    private string Latest(OutsideSource agent, string text)
    {
        if (text.Length <= MaxCharacters) return new OutsideText(agent, text).Framed();
        var cut = new AgentWorkCutHoles(text.Length - MaxCharacters);
        string latest = new OutsideText(agent, text[^MaxCharacters..]).Framed();
        return $"{MessageText.Format(SubSessionToolMessage.AgentWorkCut, cut)}\n{latest}";
    }
}
