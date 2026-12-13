namespace LouisAgent.Core.Usage.Records;

/// <summary>
/// Who the work is for, beyond the session: the task (e.g. "fix:e8b0b572223d"), the orchestrator run it belongs to, and
/// the service. Lets a ledger total a fix or a whole run across both agents (F1-S3).
/// </summary>
/// <param name="Parent">
/// For a sub-session (F5-S5): the turn that opened it, <c>{session}#{turn}</c>, so a parent turn's records and its
/// children's can be added up together.
/// </param>
/// <param name="Visitor">
/// For a visitor's session (F7.1): who they are for the day, as a keyed hash the host makes of their address, never the
/// address, so a ledger can add up one visitor's day.
/// </param>
/// <param name="Cause">
/// Why the turn ran, as its host set it: one short opaque tag, never the session's id, kept on the turn's ledger rows
/// and audit lines alike.
/// </param>
public sealed record UsageTags(
    string? Task,
    string? Run,
    string? Service,
    string? Parent = null,
    string? Visitor = null,
    string? Cause = null)
{
    public static readonly UsageTags None = new(null, null, null);
}
