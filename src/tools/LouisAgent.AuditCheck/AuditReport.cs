using LouisAgent.Abstractions.Messages;
using LouisAgent.AuditCheck.Messages;
using LouisAgent.AuditCheck.Messages.Holes.Chain;
using LouisAgent.AuditCheck.Messages.Holes.Writers;
using LouisAgent.Choices;
using LouisAgent.Core.Audit.Integrity.Reading;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Verification;
using LouisAgent.Core.Config.Choices;

namespace LouisAgent.AuditCheck;

/// <summary>
/// Turns the verifier's verdict into the lines a person reads: whether the chain holds and where it breaks, the
/// writers and what they claimed, and what no verdict can prove.
/// </summary>
public static class AuditReport
{
    /// <summary>The lines of a verdict, in the order a person reads it.</summary>
    public static IEnumerable<string> Of(AuditVerdict verdict)
    {
        foreach (string line in DescribeVerdict(verdict)) yield return line;
        if (verdict.RetainedFromSequence is { } from)
            yield return MessageText.Format(AuditCheckText.Retained, new RetainedHoles(from));
        if (verdict.Tear is { } tear)
            yield return MessageText.Format(AuditCheckText.Torn,
                new TornHoles(tear.File, tear.Line, tear.Offset, tear.Length));
        foreach (string line in DescribeWriters(verdict.Writers)) yield return line;
        yield return MessageText.Format(AuditCheckText.LimitsHeader);
        foreach (AuditLimit limit in verdict.Limits) yield return WordsOf(limit);
    }

    /// <summary>What a verdict can't prove, in words.</summary>
    public static string WordsOf(AuditLimit limit) => MessageText.Format(limit switch
    {
        AuditLimit.TailNotProved => AuditCheckText.LimitTailNotProved,
        AuditLimit.DurabilityIsTheWriters => AuditCheckText.LimitDurabilityIsTheWriters,
        AuditLimit.EarlierFormatsNotRead => AuditCheckText.LimitEarlierFormatsNotRead,
        AuditLimit.RetainedHeadNotProved => AuditCheckText.LimitRetainedHeadNotProved,
        _ => throw new ArgumentOutOfRangeException(nameof(limit), limit, null)
    });

    /// <summary>Why a line doesn't read, in words.</summary>
    public static string WordsOf(EnvelopeProblem problem) => MessageText.Format(problem switch
    {
        EnvelopeProblem.NotJson => AuditCheckLineText.NotJson,
        EnvelopeProblem.MissingField => AuditCheckLineText.MissingField,
        EnvelopeProblem.DuplicateField => AuditCheckLineText.DuplicateField,
        EnvelopeProblem.FieldOutOfOrder => AuditCheckLineText.FieldOutOfOrder,
        EnvelopeProblem.UnexpectedField => AuditCheckLineText.UnexpectedField,
        EnvelopeProblem.WrongType => AuditCheckLineText.WrongType,
        EnvelopeProblem.UnknownVersion => AuditCheckLineText.UnknownVersion,
        EnvelopeProblem.NotAHash => AuditCheckLineText.NotAHash,
        EnvelopeProblem.StrayBytes => AuditCheckLineText.StrayBytes,
        EnvelopeProblem.HashMismatch => AuditCheckLineText.HashMismatch,
        EnvelopeProblem.TornOutOfShape => AuditCheckLineText.TornOutOfShape,
        _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, null)
    });

    /// <summary>Says whether the chain holds, or where it breaks and why, and how many lines hold up to there.</summary>
    private static IEnumerable<string> DescribeVerdict(AuditVerdict verdict)
    {
        var lines = new LinesHoles(verdict.Lines);
        if (verdict.Break is not { } broken)
        {
            yield return MessageText.Format(AuditCheckText.Intact);
            yield return MessageText.Format(AuditCheckText.LinesHold, lines);
            yield break;
        }

        string problem = MessageText.Format(WordsOf(broken.Problem));
        yield return MessageText.Format(AuditCheckText.Broken,
            new BrokenHoles(broken.File, broken.Line, broken.Sequence, problem));
        if ((broken.Reason ?? (broken.Envelope is { } envelope ? WordsOf(envelope) : null)) is { } detail)
            yield return MessageText.Format(AuditCheckText.Detail, new DetailHoles(detail));
        yield return MessageText.Format(AuditCheckText.LinesHoldBeforeTheBreak, lines);
    }

    /// <summary>The words that name where a chain breaks, as the message to format.</summary>
    private static AuditCheckText WordsOf(ChainProblem problem) => problem switch
    {
        ChainProblem.LineUnreadable => AuditCheckText.ProblemLineUnreadable,
        ChainProblem.SequenceNotNext => AuditCheckText.ProblemSequenceNotNext,
        ChainProblem.PreviousNotTheLineBefore => AuditCheckText.ProblemPreviousNotTheLineBefore,
        ChainProblem.TornNotNamed => AuditCheckText.ProblemTornNotNamed,
        ChainProblem.RecordUnreadable => AuditCheckText.ProblemRecordUnreadable,
        _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, null)
    };

    /// <summary>
    /// Says each writer and its claim, then once for each writer whose claim says Windows and a file store that its
    /// record isn't independent evidence: the claim names the operating system and can never say Development, so
    /// every Windows file writer is said so. A database writer's lines aren't on that machine's disk, so it isn't.
    /// </summary>
    private static IEnumerable<string> DescribeWriters(IReadOnlyList<AuditVerdict.WriterLines> writers)
    {
        if (writers.Count == 0) yield break;

        yield return MessageText.Format(AuditCheckText.WritersHeader);
        foreach (AuditVerdict.WriterLines writer in writers) yield return DescribeWriter(writer);
        foreach (string windows in writers
                     .Where(writer => writer.Claim is { Os: OsFamily.Windows, Store: AuditStoreKind.File })
                     .Select(writer => writer.Writer).Distinct())
            yield return MessageText.Format(AuditCheckText.WindowsIsNotIndependent, new WindowsHoles(windows));
    }

    /// <summary>Says one writer: its lines and what it claimed about where they were kept.</summary>
    private static string DescribeWriter(AuditVerdict.WriterLines writer)
    {
        if (writer.Claim is not { } claim)
            return MessageText.Format(AuditCheckText.WriterNoClaim, new WriterLinesHoles(writer.Writer, writer.Lines));

        if (claim.Store == AuditStoreKind.Mongo)
            return MessageText.Format(AuditCheckText.WriterClaimedInDatabase,
                new WriterInDatabaseHoles(writer.Writer, writer.Lines, claim.Os.Wire()));

        return MessageText.Format(AuditCheckText.WriterClaimed, new WriterClaimedHoles(writer.Writer, writer.Lines,
            claim.Os.Wire(), claim.Store.Wire(),
            claim.FileSystem ?? MessageText.Format(AuditCheckText.UnreadFileSystem),
            SayYesOrNo(claim.DataAcknowledged), SayYesOrNo(claim.ReachesPersistentMedia),
            SayYesOrNo(claim.NewNamesDurable)));
    }

    /// <summary>The word for a claim that holds, or does not.</summary>
    private static string SayYesOrNo(bool value) => MessageText.Format(value ? AuditCheckText.Yes : AuditCheckText.No);
}
