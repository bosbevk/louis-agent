using LouisAgent.Core.Audit.Integrity;
using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Audit.Verification;

/// <summary>
/// What the verifier found: how many available lines hold as one chain, where that chain ends, the first place
/// it breaks, a torn last line, and what each writer claimed for its lines. A whole chain can still have lost its
/// last lines, which no verdict can tell.
/// </summary>
/// <param name="Lines">The whole lines that hold, from the first retained line to a break or the end.</param>
/// <param name="End">Where the chain that holds ends.</param>
/// <param name="Break">The first place the chain breaks, or none.</param>
/// <param name="Tear">
/// Where the record's end is torn: the first torn bytes no line names yet, left by a write cut off before its end.
/// </param>
public sealed record AuditVerdict(long Lines, ChainTip End, ChainBreak? Break, TornTail? Tear)
{
    private static readonly AuditLimit[] EveryLimit =
        [AuditLimit.TailNotProved, AuditLimit.DurabilityIsTheWriters, AuditLimit.EarlierFormatsNotRead];

    /// <summary>Nothing breaks the chain; a torn last line doesn't, since a cut-off write leaves one.</summary>
    public bool IsIntact => Break is null;

    /// <summary>
    /// The lines that hold, by their writer and the claim it had stated when it wrote them, in the order each first
    /// appears; a writer's lines before its claim, or a sink's never opened, have none.
    /// </summary>
    public IReadOnlyList<WriterLines> Writers { get; init; } = [];

    /// <summary>The first retained sequence when older months have been retired.</summary>
    public long? RetainedFromSequence { get; init; }

    /// <summary>What this verdict can't prove, which every verdict says.</summary>
    public IReadOnlyList<AuditLimit> Limits => RetainedFromSequence is null
        ? EveryLimit
        : [.. EveryLimit, AuditLimit.RetainedHeadNotProved];

    /// <summary>Two verdicts are the same when every field is, their writers compared entry by entry.</summary>
    public bool Equals(AuditVerdict? other) =>
        other is not null && Lines == other.Lines && End == other.End && Break == other.Break && Tear == other.Tear
        && RetainedFromSequence == other.RetainedFromSequence && Writers.SequenceEqual(other.Writers);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Lines, End, Break, Tear, Writers.Count, RetainedFromSequence);

    /// <summary>A writer's lines under one claim, or under none.</summary>
    /// <param name="Writer">The writer the lines name.</param>
    /// <param name="Claim">What it asserted when it opened the folder, or none when it hadn't stated it.</param>
    /// <param name="Lines">How many of its lines, the claim's own among them.</param>
    public sealed record WriterLines(string Writer, AuditEvent.WriterClaim? Claim, long Lines);
}
