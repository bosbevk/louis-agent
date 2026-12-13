using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Audit.Records.Attribution;

namespace LouisAgent.Core.Agent.Audit.Authority;

/// <summary>
/// What the running turn's calls run under: the agent the turn runs as, and the host's policy when it named one.
/// Every call's line in the turn says who ran it, for whom, and what let it from here.
/// </summary>
/// <param name="Agent">The agent the turn runs as.</param>
/// <param name="Policy">The host's policy, by its class's name; none when the engine was built without one.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
internal sealed record TurnAuthority(string Agent, string? Policy)
{
    /// <summary>
    /// A turn of this engine: as the identity the host set, else as the engine itself, under its policy.
    /// </summary>
    public static TurnAuthority Of(string engine, IApprovalPolicy? policy) =>
        new(TurnIdentity.Current?.Name ?? engine, policy?.GetType().Name);

    /// <summary>Who ran a call in this turn for this principal, and what let it.</summary>
    public AuditAttribution AttributionFor(AuditPrincipal principal) =>
        new(Agent, principal, Policy is null ? AuditAuthority.NoPolicy : AuditAuthority.OfPolicy(Policy));
}
