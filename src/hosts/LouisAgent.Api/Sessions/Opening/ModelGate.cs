using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Pairs;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Usage.Records;

namespace LouisAgent.Api.Sessions.Opening;

/// <summary>
/// Decides who may open a chat on a pair other than the host's default: only the operator, with the key, on a chat of
/// their own, and an open identity only in an eval run. Each check answers the refusal, naming the default, or none.
/// </summary>
/// <remarks>
/// Guard clauses, closed by default: the dearer model is a right the code grants, so anything not plainly the
/// operator's own chat stays on the default, when it is created and when it is brought back.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal static class ModelGate
{
    /// <summary>
    /// At the door, before a visitor's opening is narrowed: an open identity leaves the default only in an operator's
    /// run, and a keyed opening without its run is told to bring it.
    /// </summary>
    public static string? CheckAtTheDoor(ModelPair? pair, ModelPairs pairs, bool admitted, bool operatorsRun,
        bool keyed)
    {
        if (!admitted || operatorsRun || pairs.IsDefault(pair)) return null;
        if (!keyed) return NeedsTheOperator(pairs);

        var needsARun = new PairNeedsARunHoles(DefaultOf(pairs));
        return MessageText.Format(ApiUserText.PairNeedsARun, needsARun);
    }

    /// <summary>
    /// Once its owner is known: only a keyed chat answering to the key alone, and marked as no visitor's, leaves the
    /// default, so a person's chat and a visitor's hold the chats asked for from them to it too.
    /// </summary>
    public static string? CheckOpening(ModelPair? pair, ModelPairs pairs, SessionCaller caller, UsageTags? tags,
        ChatOwner owner)
    {
        if (pairs.IsDefault(pair)) return null;
        bool operatorsOwn = caller.Keyed && tags?.Service != OpenDoor.LedgerService && owner == ChatOwner.KeyOnly;
        return operatorsOwn ? null : NeedsTheOperator(pairs);
    }

    /// <summary>
    /// When a stored chat is brought back: only a chat the key alone reaches keeps a pair off the default, so a
    /// visitor's or a person's chat stored on another answers as gone.
    /// </summary>
    public static bool KeepsOnReturn(ChatOwner owner, ModelPair? pair, ModelPairs pairs) =>
        owner == ChatOwner.KeyOnly || pairs.IsDefault(pair);

    /// <summary>The refusal of a chat that isn't the operator's own, naming the one pair it may open on.</summary>
    private static string NeedsTheOperator(ModelPairs pairs)
    {
        var needsTheOperator = new PairNeedsTheOperatorHoles(DefaultOf(pairs));
        return MessageText.Format(ApiUserText.PairNeedsTheOperator, needsTheOperator);
    }

    /// <summary>The host's default pair as people say it.</summary>
    private static string DefaultOf(ModelPairs pairs) => pairs.Default?.Text ?? ModelPairs.NoPair;
}
