using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Agent.Audit;

/// <summary>
/// What became of a call, by one rule: a read that returns ran, one that throws failed, and one stopped was cancelled.
/// An effect that returns ran, unless it was reported cut off, and any other end is unknown, unless the tool said that
/// it did nothing.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0144-auditable-tool-execution.md">ADR 0144: auditable tool execution</seealso>
internal static class CallOutcome
{
    /// <summary>
    /// The outcome of a call that returned, by whether the tool only reads and whether its outcome was reported
    /// unknown.
    /// </summary>
    public static AuditOutcome Returned(bool readOnly, bool reportedUnknown) =>
        reportedUnknown && !readOnly ? AuditOutcome.Unknown : AuditOutcome.Ran;

    /// <summary>The outcome of a call that threw this, by whether the tool only reads.</summary>
    public static AuditOutcome Of(Exception thrown, bool readOnly) =>
        (thrown, readOnly) switch
        {
            (EffectNotAppliedException, _) => AuditOutcome.Failed,
            (OperationCanceledException, true) => AuditOutcome.Cancelled,
            (_, true) => AuditOutcome.Failed,
            _ => AuditOutcome.Unknown
        };
}
