namespace LouisAgent.Core.Audit.Records.Arguments;

/// <summary>What kind of JSON value an argument was, as the record keeps it.</summary>
public enum AuditValueKind
{
    /// <summary>A string.</summary>
    Text,

    /// <summary>A number, hashed as the token the model sent.</summary>
    Number,

    /// <summary>A true or false.</summary>
    Boolean,

    /// <summary>A JSON null: nothing to keep or hash.</summary>
    Null,

    /// <summary>An object, hashed in its compact form.</summary>
    Object,

    /// <summary>An array, hashed in its compact form.</summary>
    Array,

    /// <summary>A value .NET can't read, hashed over its raw bytes, or over a fixed label when it has none.</summary>
    Unreadable
}
