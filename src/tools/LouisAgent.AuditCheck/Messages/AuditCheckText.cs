using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.AuditCheck.Messages.Holes.Chain;
using LouisAgent.AuditCheck.Messages.Holes.Writers;

namespace LouisAgent.AuditCheck.Messages;

/// <summary>What the audit check says (ADR 0009: a text is a member of a message enum).</summary>
public enum AuditCheckText
{
    [Description("Give one argument: the audit folder, the one that holds format-4/ or a copy of it.")]
    Usage,

    [Holes(typeof(ReasonHoles))]
    [Description("Can't check this folder: {Reason}")]
    CannotCheck,

    [Description("The chain is intact.")]
    Intact,

    [Holes(typeof(LinesHoles))]
    [Description("Lines that hold: {Lines}.")]
    LinesHold,

    [Holes(typeof(BrokenHoles))]
    [Description("The chain is broken at line {Line} of {File}, where sequence {Sequence} was due: {Problem}")]
    Broken,

    [Holes(typeof(LinesHoles))]
    [Description("Lines that hold before it: {Lines}.")]
    LinesHoldBeforeTheBreak,

    [Holes(typeof(DetailHoles))]
    [Description("The reader says: {Detail}")]
    Detail,

    [Description("The line isn't a whole, untouched line: it was changed, cut, or isn't one at all.")]
    ProblemLineUnreadable,

    [Description("The line's sequence isn't the one after the line before it: a line is missing or out of order.")]
    ProblemSequenceNotNext,

    [Description("The line doesn't name the hash of the line before it: that line was written again.")]
    ProblemPreviousNotTheLineBefore,

    [Description("The line doesn't name exactly the torn bytes before it since the last whole line.")]
    ProblemTornNotNamed,

    [Description("The line is whole and chained, but the record inside it isn't one this build reads.")]
    ProblemRecordUnreadable,

    [Holes(typeof(RetainedHoles))]
    [Description("Older months were retired: the chain is read from sequence {From} on.")]
    Retained,

    [Holes(typeof(TornHoles))]
    [Description("The record ends with a torn line at line {Line} of {File}: {Length} bytes from offset {Offset}, left by a write cut off. A torn end doesn't break the chain.")]
    Torn,

    [Description("Writers and what each claimed when it opened the folder:")]
    WritersHeader,

    [Holes(typeof(WriterLinesHoles))]
    [Description("{Writer}: lines {Lines}, written before it stated a claim.")]
    WriterNoClaim,

    [Holes(typeof(WriterClaimedHoles))]
    [Description("{Writer}: lines {Lines}, claimed {Os}, its record in the {Store} store, on {FileSystem}; writes acknowledged: {Acknowledged}; reach persistent media: {ReachesMedia}; new names durable: {NamesDurable}.")]
    WriterClaimed,

    [Holes(typeof(WriterInDatabaseHoles))]
    [Description("{Writer}: lines {Lines}, claimed {Os}, its record in the mongo store; its lines were acknowledged by the database, and no more is claimed.")]
    WriterClaimedInDatabase,

    [Description("yes")]
    Yes,

    [Description("no")]
    No,

    [Description("a file system it couldn't read")]
    UnreadFileSystem,

    [Holes(typeof(WindowsHoles))]
    [Description("{Writer} claimed Windows: its record is not independent evidence, wherever it ran, since the claim names the operating system and can't tell a development run from another.")]
    WindowsIsNotIndependent,

    [Description("What this check can't prove:")]
    LimitsHeader,

    [Description("That the tail is all there: lines cut off the end, or a newer month's file gone whole, leave a chain that still holds.")]
    LimitTailNotProved,

    [Description("How durable a line was when written: that is only what its writer asserted when it opened the folder, never proved, and the folder may have been copied since.")]
    LimitDurabilityIsTheWriters,

    [Description("Anything in an earlier format: lines of an earlier format, at the folder's top, are not examined.")]
    LimitEarlierFormatsNotRead,

    [Description("Anything before the retained start: the retained chain begins at a local anchor, and earlier records were not verified.")]
    LimitRetainedHeadNotProved
}
