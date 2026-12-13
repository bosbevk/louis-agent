using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Messages.Holes;
using LouisAgent.Core.Audit.Messages.Holes.Answers;
using LouisAgent.Core.Audit.Messages.Holes.Chains;
using LouisAgent.Core.Audit.Messages.Holes.Folders;
using LouisAgent.Core.Audit.Messages.Holes.Locks;
using LouisAgent.Core.Audit.Messages.Holes.Records;
using LouisAgent.Core.Audit.Messages.Holes.Requests;

namespace LouisAgent.Core.Audit.Messages;

/// <summary>Exception texts for the audit record: what stopped it, and what brings it back.</summary>
public enum AuditErrorMessage
{
    [Description(
        "The audit record at {Where} could not be written ({Reason}), and takes no calls until its process restarts")]
    [Holes(typeof(AuditWriteFailedHoles))]
    AuditWriteFailed,

    [Description(
        "The audit record at {Where} takes no calls until its process restarts: an earlier write failed ({Reason})")]
    [Holes(typeof(AuditBrokenHoles))]
    AuditBroken,

    [Description("The last line of {File} isn't a whole audit line, so nothing is appended after it")]
    [Holes(typeof(LastLineNotWholeHoles))]
    LastLineNotWhole,

    [Description("{Folder} could not be synced, so a new name in it may not survive a power cut: error {Code}")]
    [Holes(typeof(FolderNotSyncedHoles))]
    FolderNotSynced,

    [Description("This OS has no file lock .NET can take, so {Path} can't keep two writers of the audit record apart")]
    [Holes(typeof(NoFileLockHoles))]
    NoFileLock,

    [Description(
        "Recovery ended no call: whether the writer of {Operation} lives is unknown, as {LockFile} can't be looked at")]
    [Holes(typeof(WriterNotInspectableHoles))]
    WriterNotInspectable,

    [Description("This engine keeps no audit record, so no tool runs: its host named no audit sink")]
    NoSink,

    [Description("""
        The audit record at {Where} wasn't written: {Lock} stayed taken by another writer for {Wait}, longer than Limits:Host:AuditLockTimeout allows
        """)]
    [Holes(typeof(AuditLockTimedOutHoles))]
    AuditLockTimedOut,

    [Description("""
        The audit record can't be kept in {Folder}: {Link} is a link, so the record would be written wherever it leads; name a folder no link is on the way to
        """)]
    [Holes(typeof(AuditFolderLinkedHoles))]
    AuditFolderLinked,

    [Description("""
        The audit record at {Where} went back: this process wrote it up to line {Written}, and its end is now line {End}, so the record was moved, cut or replaced; it takes no calls until its process restarts
        """)]
    [Holes(typeof(AuditEndWentBackHoles))]
    AuditEndWentBack,

    [Description("""
        The audit record wasn't written for {Tool}: its record can't be written as a line ({Reason}); this call is refused, and the record takes the next
        """)]
    [Holes(typeof(RecordNotWrittenHoles))]
    RecordNotWritten,

    [Description("A {Kind} line of schema {Schema} isn't one this build reads: it reads schema {Reads}")]
    [Holes(typeof(RecordSchemaUnknownHoles))]
    RecordSchemaUnknown,

    [Description("The record is null, not an object")]
    RecordNotAnObject,

    [Description("""
        Recovery wrote nothing: line {Line} of {File} holds a record this build can't read ({Reason}), and a guess about it could end a call still running
        """)]
    [Holes(typeof(RecordUnreadableHoles))]
    RecordUnreadable,

    [Description("The argument '{Name}' on a line has no shape the audit record writes")]
    [Holes(typeof(ArgumentShapeUnknownHoles))]
    ArgumentShapeUnknown,

    [Description("A line for {Tool} holds a null where an argument's entry belongs")]
    [Holes(typeof(ArgumentEntryMissingHoles))]
    ArgumentEntryMissing,

    [Description("A line's summary of the keys its tool doesn't declare has no shape the audit record writes")]
    UndeclaredShapeUnknown,

    [Description("""
        The decision line on call '{Call}' must name its tool once: readable in tool, or as its keyed hash in toolHash
        """)]
    [Holes(typeof(DecisionToolShapeUnknownHoles))]
    DecisionToolShapeUnknown,

    [Description("""
        The decision line on call '{Call}' has answeredAt out of place: only an approval or a rejection carries when the person answered, and each always does
        """)]
    [Holes(typeof(AnswerTimeOutOfPlaceHoles))]
    AnswerTimeOutOfPlace,

    [Description("""
        The decision line on call '{Call}' has firstRequest out of place: only a remembered approval names the first request it stands on, and each always does
        """)]
    [Holes(typeof(FirstRequestOutOfPlaceHoles))]
    FirstRequestOutOfPlace,

    [Description("""
        The request {Request} is about a {Type}, which isn't a function call, so the audit record can't say what it would run; the turn stops before anyone is shown it
        """)]
    [Holes(typeof(RequestNotAFunctionCallHoles))]
    RequestNotAFunctionCall,

    [Description("""
        {Audit} holds no {Format} folder, so it holds no record this build reads; earlier formats, whose lines are at its top, aren't read
        """)]
    [Holes(typeof(FormatFolderMissingHoles))]
    FormatFolderMissing,

    [Description("""
        {Folder} holds no segment of the audit record: a store that opened writes a line, so this record never finished opening or lost its lines, and isn't called intact
        """)]
    [Holes(typeof(FormatFolderEmptyHoles))]
    FormatFolderEmpty,

    [Description("""
        {Segment} is a link, so the audit record's lines would be read or written wherever it leads; a segment is a file in its folder, never a link
        """)]
    [Holes(typeof(SegmentLinkedHoles))]
    SegmentLinked,
}
