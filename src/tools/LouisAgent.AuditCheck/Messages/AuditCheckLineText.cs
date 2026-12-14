using System.ComponentModel;

namespace LouisAgent.AuditCheck.Messages;

/// <summary>Why a line of the record doesn't read, in the words the check says it with (ADR 0009).</summary>
public enum AuditCheckLineText
{
    [Description("it isn't JSON.")]
    NotJson,

    [Description("a field every line must have isn't there.")]
    MissingField,

    [Description("a field is there twice.")]
    DuplicateField,

    [Description("a field stands where another belongs: the order is v, seq, prev, record, hash.")]
    FieldOutOfOrder,

    [Description("it holds a field a line doesn't have, or one whose name is escaped.")]
    UnexpectedField,

    [Description("a value is of the wrong kind: the line or its record isn't an object, or a number isn't a whole one.")]
    WrongType,

    [Description("it names a version of the line this build doesn't know.")]
    UnknownVersion,

    [Description("the previous hash or the hash isn't 64 lowercase hex characters.")]
    NotAHash,

    [Description("there are bytes before or after the line.")]
    StrayBytes,

    [Description("its hash isn't the hash of its bytes: the line was changed after it was written.")]
    HashMismatch,

    [Description("its list of torn bytes isn't at least one entry of a file, an offset, a length and a hash, in that order.")]
    TornOutOfShape
}
