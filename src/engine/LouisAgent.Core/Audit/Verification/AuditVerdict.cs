using LouisAgent.Core.Audit.Integrity;

namespace LouisAgent.Core.Audit.Verification;

/// <summary>
/// What the verifier found: how many lines hold as one chain from the start, where that chain ends, the first place
/// it breaks, and a torn last line. A whole chain can still have lost its last lines, which no verdict can tell.
/// </summary>
/// <param name="Lines">The whole lines that hold, from the first, up to a break or the end.</param>
/// <param name="End">Where the chain that holds ends.</param>
/// <param name="Break">The first place the chain breaks, or none.</param>
/// <param name="Tear">
/// Where the record's end is torn: the first torn bytes no line names yet, left by a write cut off before its end.
/// </param>
public sealed record AuditVerdict(long Lines, ChainTip End, ChainBreak? Break, TornTail? Tear)
{
    /// <summary>Nothing breaks the chain; a torn last line doesn't, since a cut-off write leaves one.</summary>
    public bool IsIntact => Break is null;

    /// <summary>What this verdict can't prove, which every verdict says.</summary>
    public IReadOnlyList<AuditLimit> Limits => EveryLimit;

    private static readonly AuditLimit[] EveryLimit = [AuditLimit.TailNotProved, AuditLimit.DurabilityIsTheWriters];
}
