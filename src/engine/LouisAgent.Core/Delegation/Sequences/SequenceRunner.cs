using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs;
using LouisAgent.Abstractions.Packs.Sequences;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Delegation.Addresses.Peers;
using LouisAgent.Core.Delegation.Agents;
using LouisAgent.Core.Delegation.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.Asks;
using LouisAgent.Core.Delegation.Messages.Holes.Sequences.Rules;
using LouisAgent.Core.Delegation.SubSessions;
using LouisAgent.Core.Delegation.SubSessions.Peers;
using LouisAgent.Core.Sessions;
using LouisAgent.Core.Usage.Sinks;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Core.Delegation.Sequences;

/// <summary>
/// Runs one of the turn's identity's sequences: asks each step in order, hands each the message its
/// <see cref="StepInput"/> says, does what its <see cref="StepFailure"/> says when one fails, and gives back the last
/// answer with a line naming every step.
/// </summary>
/// <remarks>
/// Prompt chaining with a gate between the steps, the "predefined code path" of Anthropic's Building effective agents
/// (2024-12-19): code holds the order, so no model can skip a step or ask them the other way round. Each step goes
/// through <see cref="StepAsk"/>, the same checks one ask keeps. The sequence's own key joins the chain of asks, so no
/// step of it can be the sequence again.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0117-one-address-for-every-agent-call.md">ADR 0117: one address for every agent call</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0031-orchestration-is-an-engine-function.md">ADR 0031: orchestration is an engine function</seealso>
public sealed class SequenceRunner
{
    private readonly IReadOnlyList<IAgentIdentity> _identities;
    private readonly DelegationLimits _limits;
    private readonly StepAsk _steps;

    /// <summary>
    /// The runner on this instance's peers, their keys, its identities and its pairs, with the host's limits: the wait
    /// for one ask and the deepest level an ask may open.
    /// </summary>
    public SequenceRunner(IReadOnlyDictionary<string, Uri> peers,
        IReadOnlyList<IAgentIdentity> identities,
        string? apiKey,
        DelegationLimits limits,
        HttpClient? http = null,
        TimeProvider? time = null,
        IUsageSink? usageSink = null,
        IReadOnlyDictionary<string, string>? peerKeys = null,
        ModelPairs? pairs = null)
    {
        _identities = identities;
        _limits = limits;
        var client = http ?? PeerHttp.Shared;
        var clock = time ?? TimeProvider.System;
        var keys = PeerHttp.KeysByPeer(peers, peerKeys ?? new Dictionary<string, string>());
        _steps = new StepAsk(peers, identities, PeerSession.For(client, apiKey, usageSink, clock, keys),
            new PeerIdentities(new PeerHttp(client, apiKey, keys), clock), limits.PeerTimeout, limits.MaxDepth,
            pairs ?? ModelPairs.None);
    }

    /// <summary>
    /// Runs the sequence for the turn's identity, the first step on <paramref name="message"/> and every step on the
    /// pair its ask named, else each on the pair its own file names, and gives back the answer its model reads.
    /// </summary>
    /// <remarks>
    /// Guard clauses (Fowler): an identity to run it for, a sequence that keeps the rules, a first message a step can
    /// hold, a chain it isn't in already, then the steps.
    /// </remarks>
    public async Task<string> RunAsync(AgentSequence sequence, string message, ModelPair? pair,
        CancellationToken cancellationToken = default, List<AttachmentRequest>? attachments = null)
    {
        if (AgentAsks.AskerOf(_identities) is not { } owner) return MessageText.Format(SubSessionToolMessage.AskerNone);
        if (IdentitySequences.Of(owner).RefusalOf(sequence) is { } broken) return broken;
        // The first message is the asker's task, so it is never cut: too long for a step, no step is asked.
        if (message.Length > _limits.SequenceStepInputCharacters)
        {
            var tooLong = new SequenceFirstMessageTooLongHoles(sequence.Name, message.Length,
                _limits.SequenceStepInputCharacters);
            return MessageText.Format(SequenceToolMessage.SequenceFirstMessageTooLong, tooLong);
        }

        string key = $"{owner.Name}.{sequence.Name}";
        if (TurnChain.Current.Contains(key))
        {
            var inChain = new AskInChainHoles(key, string.Join(" > ", TurnChain.Current));
            return MessageText.Format(SubSessionToolMessage.AskInChain, inChain);
        }

        IReadOnlyList<string> chain = [.. TurnChain.Current, key];
        var done = new List<StepOutcome>();
        for (int index = 0; index < sequence.Steps.Count; index++)
        {
            int number = index + 1;
            string step = sequence.Steps[index], input = StepMessage.For(_limits, sequence.Input, message, done);
            var outcome = await AskAsync(sequence.Failure,
                () => _steps.AskAsync(owner, number, step, input, pair, chain, attachments ?? [], cancellationToken));
            // A step left out is kept, so the answer's line names it; any other failure ends the sequence here.
            if (outcome.Failed && sequence.Failure != StepFailure.Skip)
                return SequenceAnswer.Stopped(sequence, outcome, done);
            done.Add(outcome);
        }

        return SequenceAnswer.Finished(sequence, done);
    }

    /// <summary>Asks the step, and once more when it failed and the sequence says to try again.</summary>
    /// <remarks>
    /// A switch on the shape (ADR 0051): only a failure under <see cref="StepFailure.RetryOnce"/> is asked again.
    /// What a failure does after that is the loop's: stop, or leave the step out.
    /// </remarks>
    private static async Task<StepOutcome> AskAsync(StepFailure failure, Func<Task<StepOutcome>> ask)
    {
        var first = await ask();
        return (first.Failed, failure) switch
        {
            (true, StepFailure.RetryOnce) => await ask(),
            _ => first
        };
    }
}
