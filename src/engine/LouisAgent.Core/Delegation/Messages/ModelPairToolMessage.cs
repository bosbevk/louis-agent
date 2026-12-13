using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Delegation.Messages.Holes.Addresses;
using LouisAgent.Core.Delegation.Messages.Holes.Pairs;

namespace LouisAgent.Core.Delegation.Messages;

/// <summary>
/// Why the ask tool refused the model and effort an ask runs on: none for an agent whose file names none, or half; any
/// for a lookup agent; an effort that isn't one; a pair this server doesn't run; one off the default in a chat held to
/// it, an agent's or a lookup agent's; or another pair for an agent this chat kept, on a pair or on its server's
/// default.
/// </summary>
/// <remarks>
/// Its own enum beside <see cref="SubSessionToolMessage"/>, which holds one ask's texts and has no room left under
/// the size limit. A refusal that lists pairs lists this server's, the default marked, so the model can ask again; a
/// kept agent's and a held lookup agent's name only their own, since the model can't change it.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0117-one-address-for-every-agent-call.md">ADR 0117: one address for every agent call</seealso>
public enum ModelPairToolMessage
{
    [Description("""
                 Error: the file of '{Address}' names no model and effort for it to run on, so the ask must: name both in model and effort. The pairs here: {Pairs}.
                 """)]
    [Holes(typeof(AskNeedsPairHoles))]
    AskNeedsPair,

    [Description("""
                 Error: asking '{Address}' takes both model and effort, or neither to run it on the pair its file names. The pairs here: {Pairs}.
                 """)]
    [Holes(typeof(HalfAPairHoles))]
    HalfAPair,

    [Description("""
                 Error: '{Address}' is a lookup agent, which runs on the models this instance sets for it. Ask it without model and effort.
                 """)]
    [Holes(typeof(AddressHoles))]
    PairOnlyForAgents,

    [Description("Error: '{Effort}' is no effort. Name one of: {Efforts}.")]
    [Holes(typeof(EffortUnknownHoles))]
    EffortUnknown,

    [Description("""
                 Error: this server runs no model at '{Pair}', so nothing was asked. Name one of its pairs, as your voice gives them: {Pairs}.
                 """)]
    [Holes(typeof(PairNotHereHoles))]
    PairNotHere,

    [Description("""
                 Error: in this chat other agents are asked only on this server's default pair, so '{Pair}' can't be used and nothing was asked. Ask on the default: {Pairs}.
                 """)]
    [Holes(typeof(PairHeldToTheDefaultHoles))]
    PairHeldToTheDefault,

    [Description("""
                 Error: '{Address}' runs on '{Pair}', and in this chat agents run only on this server's default, so nothing was asked.
                 """)]
    [Holes(typeof(AgentPairHoles))]
    LookupHeldToTheDefault,

    [Description("""
                 Error: this chat's conversation with '{Address}' runs on '{Pair}' and can go on only on that pair, so nothing was asked. Ask again with model and effort set to that pair, or with neither.
                 """)]
    [Holes(typeof(AgentPairHoles))]
    KeptOnAnotherPair,

    [Description("""
                 Error: this chat's conversation with '{Address}' runs on its server's default and can go on only on that, so nothing was asked. Ask again with neither model nor effort.
                 """)]
    [Holes(typeof(AddressHoles))]
    KeptOnTheDefault
}
