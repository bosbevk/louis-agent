namespace LouisAgent.Core.Audit.Verification;

/// <summary>What a verdict on the audit record can't prove, however whole the chain is.</summary>
public enum AuditLimit
{
    /// <summary>
    /// The tail is all there: lines cut off the end, or a newer month's file gone whole, leave a chain that holds.
    /// </summary>
    TailNotProved,

    /// <summary>
    /// How durable the lines were is the writer's, and the folder doesn't record it. On Linux the flush is
    /// documented to reach past the disk's cache and a new name is synced; elsewhere the OS acknowledged the data,
    /// but persistence past the disk's cache and a new file's name aren't established, so a power cut there looks
    /// like a cut tail.
    /// </summary>
    DurabilityIsTheWriters,
}
