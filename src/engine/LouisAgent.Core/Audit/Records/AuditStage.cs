namespace LouisAgent.Core.Audit.Records;

/// <summary>Whether a line of the audit record says a call is starting, or that it has ended.</summary>
public enum AuditStage
{
    /// <summary>The call is about to run; only an effect gets one, written to the disk first.</summary>
    Started,

    /// <summary>The call is over, and the line says what became of it.</summary>
    Ended,
}
