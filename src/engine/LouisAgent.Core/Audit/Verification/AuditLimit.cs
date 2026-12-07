namespace LouisAgent.Core.Audit.Verification;

/// <summary>What a verdict on the audit record can't prove, however whole the chain is.</summary>
public enum AuditLimit
{
    /// <summary>
    /// The tail is all there: lines cut off the end, or a newer month's file gone whole, leave a chain that holds.
    /// </summary>
    TailNotProved,

    /// <summary>
    /// How durable the lines were when written is unproved: the record doesn't keep its writer's guarantee, and a
    /// folder may have been copied or moved, so the folder's file system today is no evidence of it.
    /// </summary>
    DurabilityIsTheWriters,
}
