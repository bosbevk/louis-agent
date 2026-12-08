namespace LouisAgent.Core.Audit.Integrity.Reading;

/// <summary>Why a line of the audit record is not a whole, untouched envelope.</summary>
public enum EnvelopeProblem
{
    /// <summary>It isn't JSON.</summary>
    NotJson,

    /// <summary>A field the envelope must have isn't there.</summary>
    MissingField,

    /// <summary>A field is there twice.</summary>
    DuplicateField,

    /// <summary>A field stands where another belongs: the order is v, seq, prev, record, hash.</summary>
    FieldOutOfOrder,

    /// <summary>A field the envelope doesn't have, or one whose name is escaped.</summary>
    UnexpectedField,

    /// <summary>A value is of the wrong kind: the line or its record not an object, a number not a whole one.</summary>
    WrongType,

    /// <summary>The line names a version of the envelope this reader doesn't know.</summary>
    UnknownVersion,

    /// <summary>The previous hash or the hash isn't 64 lowercase hex characters.</summary>
    NotAHash,

    /// <summary>There are bytes before or after the envelope.</summary>
    StrayBytes,

    /// <summary>The line's hash isn't the hash of its bytes: the line was changed after it was written.</summary>
    HashMismatch,

    /// <summary>
    /// The torn field isn't a list of at least one torn bytes, each a file, an offset, a length and a hash, in that
    /// order.
    /// </summary>
    TornOutOfShape,
}
