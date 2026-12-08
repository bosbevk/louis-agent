using LouisAgent.Abstractions.Tools.Outcomes;
using LouisAgent.Core.Audit.Records;

namespace LouisAgent.Core.Agent.Audit;

/// <summary>
/// What became of a call, by one rule. A read that returns ran, one that throws failed, one stopped was cancelled. An
/// effect that returns ran, and any other end is unknown, unless the tool said first that it did nothing.
/// </summary>
internal static class CallOutcome
{
    /// <summary>The outcome of a call that returned.</summary>
    public static AuditOutcome Returned => AuditOutcome.Ran;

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
