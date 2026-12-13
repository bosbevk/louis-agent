using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Audit.Decisions;
using LouisAgent.Core.Audit.Records.Attribution;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Audit.Authority;

/// <summary>
/// What the running turn's calls run under: the agent the turn runs as, the host's policy when it named one, and the
/// person's approvals the turn opened with. Every line in the turn says who acted, for whom, and what let it from here.
/// </summary>
/// <param name="Agent">The agent the turn runs as.</param>
/// <param name="Policy">The host's policy, by its class's name; none when the engine was built without one.</param>
/// <param name="Approved">
/// The approvals that took effect as the turn opened, a person's own or remembered from an earlier one, by their call's
/// id.
/// </param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
internal sealed record TurnAuthority(string Agent, string? Policy, IReadOnlyDictionary<string, GivenAnswer> Approved)
{
    /// <summary>
    /// A turn of this engine: as the identity the host set, else as the engine itself, under its policy, with the
    /// person's answers that took effect as it opened.
    /// </summary>
    public static TurnAuthority Of(string engine, IApprovalPolicy? policy, IEnumerable<GivenAnswer> answers)
    {
        var approved = new Dictionary<string, GivenAnswer>(StringComparer.Ordinal);
        foreach (GivenAnswer answer in answers.Where(answer => answer.Approves))
            approved[answer.Call.CallId] = answer;
        return new TurnAuthority(TurnIdentity.Current?.Name ?? engine, policy?.GetType().Name, approved);
    }

    /// <summary>
    /// Who ran a call in this turn for this principal, and what let it: the approval of this very call, a person's
    /// own or remembered, else the turn's policy. A decision about a call names no call, so it is always the policy's.
    /// </summary>
    public AuditAttribution AttributionFor(AuditPrincipal principal, FunctionCallContent? call) =>
        new(Agent, principal, AuthorityOver(call));

    /// <summary>Who answered a request in this turn, and what decided the answer.</summary>
    public AuditAttribution AnswerFor(AuditPrincipal principal, GivenAnswer answer) =>
        new(Agent, principal, answer.Authority);

    /// <summary>What let this call run: an approval of it, else the turn's policy, else none.</summary>
    private AuditAuthority AuthorityOver(FunctionCallContent? call)
    {
        if (call is not null && Approved.TryGetValue(call.CallId, out GivenAnswer? answer) && answer.Lets(call))
            return answer.Authority;
        return Policy is null ? AuditAuthority.NoPolicy : AuditAuthority.OfPolicy(Policy);
    }
}
