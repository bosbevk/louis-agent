using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Mongo.Messages.Holes;

namespace LouisAgent.Core.Audit.Mongo.Messages;

/// <summary>
/// Exception texts for the audit record kept in MongoDB: why it won't start, and why a line wasn't written.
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
        mongosh "<the admin's address>/{Database}" --eval "var format='{Format}', user='<store user>'" --file src/engine/LouisAgent.Core.Audit.Mongo/Setup/audit-mongo-setup.js
        """)]
    [Holes(typeof(SetupCommandHoles))]
    SetupCommand,

    [Description("""
        The audit record at {Where} wasn't written: the line found no place at the record's end within {Wait}, as Limits:Host:AuditLockTimeout allows
        """)]
    [Holes(typeof(AppendTimedOutHoles))]
    AppendTimedOut,

    [Description("""
        The line at the end of the audit record at {Where}, number {Sequence}, isn't a whole audit line ({Problem}), so nothing is appended after it
        """)]
    [Holes(typeof(EndNotALineHoles))]
    EndNotALine,
}
