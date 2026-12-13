using System.Text.Json.Serialization;

namespace LouisAgent.Core.Audit.Records.Attribution;

/// <summary>
/// Who acted, for whom and under what, as a call's line keeps it: the agent that ran the call, the principal its host
/// named, the authority that let it, and why the turn ran when its host said. A rule's yes is never written as a
/// person's.
/// </summary>
/// <param name="Agent">The agent the turn ran as; none when no turn was running, since no agent ran it.</param>
/// <param name="Principal">Whom the call was for, as its host named it.</param>
/// <param name="Authority">What let the call run.</param>
/// <param name="Cause">
/// Why the turn ran, as its host set it; left out of the line when there is none, and never the session's id.
/// </param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed record AuditAttribution(
    string? Agent,
    AuditPrincipal Principal,
    AuditAuthority Authority,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Cause = null)
{
    /// <summary>
    /// A call no turn ran, such as one an outside client made through the MCP server, for no one its host named.
    /// </summary>
    public static AuditAttribution Ungated { get; } = new(null, AuditPrincipal.Unattributed, AuditAuthority.Ungated);
}
