using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Mongo.Messages.Holes;
using LouisAgent.Core.Audit.Mongo.Messages.Holes.Appends;
using LouisAgent.Core.Audit.Mongo.Messages.Holes.Leases;
using LouisAgent.Core.Audit.Mongo.Messages.Holes.Recovery;
using LouisAgent.Core.Audit.Mongo.Messages.Holes.Settings;

namespace LouisAgent.Core.Audit.Mongo.Messages;

/// <summary>
/// Exception texts for the audit record kept in MongoDB: why it won't start, why a line wasn't written, why a line
/// may or may not have been, why its writer stopped, why recovery couldn't tell whether a writer lives, and which
/// settings of its own the host refuses.
/// </summary>
public enum MongoAuditErrorMessage
{
    [Description("""
        The audit record can't be kept at {Where}: its database has no collection {Collection} this user may see, so its setup hasn't run there; as the database's admin, run {Setup}
        """)]
    [Holes(typeof(LinesMissingHoles))]
    LinesMissing,

    [Description("""
        The audit record can't be kept at {Where}: its lines have no index {Index}, which recovery reads one writer's lines through; as the database's admin, run {Setup}
        """)]
    [Holes(typeof(WriterIndexMissingHoles))]
    WriterIndexMissing,

    [Description("""
        mongosh "<the admin's address>/{Database}" --eval "var format='{Format}', user='<store user>'" --file src/engine/LouisAgent.Core.Audit.Mongo/Setup/audit-mongo-setup.js from a clone of the repository
        """)]
    [Holes(typeof(SetupCommandHoles))]
    SetupCommand,

    [Description("""
        The audit record at {Where} wasn't written: the line found no place at the record's end within {Wait}, as Limits:Host:AuditLockTimeout allows
        """)]
    [Holes(typeof(AppendTimedOutHoles))]
    AppendTimedOut,

    [Description("""
        The audit record at {Where} wasn't written: the line at its end couldn't be read ({Reason}), so where the next line goes is unknown
        """)]
    [Holes(typeof(EndUnreadHoles))]
    EndUnread,

    [Description("""
        The line at the end of the audit record at {Where}, number {Sequence}, isn't a whole audit line ({Problem}), so nothing is appended after it
        """)]
    [Holes(typeof(EndNotALineHoles))]
    EndNotALine,

    [Description("""
        The audit record at {Where} may or may not hold line {Sequence}: the answer to its insert was lost, and it wasn't found at its place, or couldn't be read back, within {Wait}, as Limits:Host:AuditLockTimeout allows, so nothing more is written after it
        """)]
    [Holes(typeof(LineNotReadBackHoles))]
    LineNotReadBack,

    [Description("""
        The audit record at {Where} takes no more lines from this process: another writer revoked the lease of its writer {Writer}, so its open calls may already be ended as unknown; start the process again
        """)]
    [Holes(typeof(LeaseRevokedHoles))]
    LeaseRevoked,

    [Description("""
        The audit record at {Where} takes no more lines from this process: its writer {Writer} renewed no lease within {Half}, half of its lease of {Lease}, so another writer may count it gone; start the process again
        """)]
    [Holes(typeof(LeaseLapsedHoles))]
    LeaseLapsed,

    [Description("""
        Recovery wrote nothing at {Where}: the document of the writer {Writer} doesn't read as a writer's lease, so whether that writer lives is unknown, and a guess could end a call still running
        """)]
    [Holes(typeof(WriterUnreadableHoles))]
    WriterUnreadable,

    [Description("""
        Recovery wrote nothing at {Where}: the other writers and their lines weren't read within {Wait}, as Limits:Host:AuditLockTimeout allows, so which writers are gone and which of their calls are open is unknown
        """)]
    [Holes(typeof(RecoveryTimedOutHoles))]
    RecoveryTimedOut,

    [Description("""
        Recovery wrote no line at {Where}: the database failed while it looked for gone writers and their open calls ({Reason}), so which writers are gone and which of their calls are open is unknown
        """)]
    [Holes(typeof(RecoveryFailedHoles))]
    RecoveryFailed,

    [Description("""
        Recovery at {Where} ended the gone writers' open calls as unknown, but couldn't raise their checkpoints within {Wait}, as Limits:Host:AuditLockTimeout allows; the next open reads their lines again and ends none of those calls twice
        """)]
    [Holes(typeof(CheckpointsNotRaisedHoles))]
    CheckpointsNotRaised,

    [Description("""
        AuditMongo:Url isn't set, and Agent:AuditStore is mongo: the audit record needs the address of its database, signing in as the store's own user, given only through the environment as AuditMongo__Url
        """)]
    UrlMissing,

    [Description("""
        AuditMongo:Url isn't an address the MongoDB driver can read; it is left out here, since it holds the store's user and password
        """)]
    UrlUnreadable,

    [Description("""
        AuditMongo:WriterLease is {Lease}, outside the {Shortest} to {Longest} a writer's lease may last
        """)]
    [Holes(typeof(WriterLeaseOutOfRangeHoles))]
    WriterLeaseOutOfRange,

    [Description("""
        Limits:Host:AuditRetentionMonths is {Months} while Agent:AuditStore is mongo: the MongoDB store keeps every line and its user can't delete one, so set Limits:Host:AuditRetentionMonths to 0, or Agent:AuditStore to file
        """)]
    [Holes(typeof(RetentionBesideMongoHoles))]
    RetentionBesideMongo,
}
