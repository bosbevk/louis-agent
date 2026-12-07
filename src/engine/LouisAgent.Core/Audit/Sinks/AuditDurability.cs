namespace LouisAgent.Core.Audit.Sinks;

/// <summary>How far a record must get before its write returns.</summary>
public enum AuditDurability
{
    /// <summary>Flushed to the disk, as an effect's start must be before the tool runs.</summary>
    Flushed,

    /// <summary>Handed to the OS, which writes it when it will.</summary>
    Buffered,
}
