namespace LouisAgent.Core.Audit.Records;

/// <summary>What became of a call, as its last line says.</summary>
public enum AuditOutcome
{
    /// <summary>It ran and returned.</summary>
    Ran,

    /// <summary>It is known to have done nothing: a read that threw, or an effect that said so first.</summary>
    Failed,

    /// <summary>A read that was stopped before it returned.</summary>
    Cancelled,

    /// <summary>
    /// An effect that may or may not have happened: it threw, timed out, was stopped, or its end was lost.
    /// </summary>
    Unknown,

    /// <summary>It was answered from a recording, and the tool never ran.</summary>
    PlayedBack,
}
