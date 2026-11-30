using System.ComponentModel;
using LouisAgent.Composition.Tools;
using LouisAgent.Composition.Agents;
using LouisAgent.Composition.Messages;
using LouisAgent.Core.Config;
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
public sealed class AgentWorkTools(
    string? apiKey = null,
    HttpClient? http = null,
    IReadOnlyDictionary<Uri, string>? peerKeys = null)
{
    /// <summary>The most it gives back: the toolsets' usual cap, the latest part kept.</summary>
    public const int MaxChars = 12_000;

    /// <summary>The toolset as the engine builds it, from the instance's key and its peers' own.</summary>
    public AgentWorkTools(AgentOptions options)
        : this(options.AgentApiKey, peerKeys: PeerHttp.KeysByPeer(options.AgentPeers, options.AgentPeerKeys))
    {
    }

    /// <summary>Asks the asked session's server for its whole work.</summary>
    private readonly SessionWorkReader _server =
        new(new PeerHttp(http ?? PeerHttp.Shared, apiKey, peerKeys), SessionWorkReader.DefaultTimeout);

    /// <summary>
    /// What the agent at an address did, as text, without its thinking: its whole session as its server tells it, so
    /// a visitor's turns in its window count too; what streamed through this chat when the server can't say.
    /// </summary>
    /// <remarks>Guard clauses (Fowler), one per reason there is nothing to read.</remarks>
    [Description(
        "Reads what an agent you asked in this chat did, step by step: what it was asked, also by the visitor in its " +
        "own window, what it said, each tool it called with what it sent, and what came back, without its thinking. " +
        "The latest 12,000 characters when it is longer.")]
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

        var steps = await _server.ReadAsync(open) ?? open.Work.Steps();
        return Latest(Retell(steps));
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

    /// <summary>The text whole, or its latest part under a line that says how much was cut.</summary>
    private static string Latest(string text)
    {
        if (text.Length <= MaxChars) return text;
        var cut = new AgentWorkCutHoles(text.Length - MaxChars);
        return $"{MessageText.Format(SubSessionToolMessage.AgentWorkCut, cut)}\n{text[^MaxChars..]}";
    }
}
