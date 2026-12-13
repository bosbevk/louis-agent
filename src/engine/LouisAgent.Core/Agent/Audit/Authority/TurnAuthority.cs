using System.Collections.Concurrent;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Core.Agent.Approvals;
using LouisAgent.Core.Agent.Audit.Decisions;
using LouisAgent.Core.Audit.Records.Attribution;
using Microsoft.Extensions.AI;

namespace LouisAgent.Core.Agent.Audit.Authority;

/// <summary>
/// What the running turn's calls run under: the agent the turn runs as, the host's policy when it named one, and the
/// person's approvals the turn opened with, each naming only the first call it lets run. Every line in the turn says
/// who acted, for whom, and what let it from here.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed class TurnAuthority
{
    /// <summary>
    /// The approvals that took effect as the turn opened and haven't let a call run yet, a person's own or remembered
    /// from an earlier one, by their call's id.
    /// </summary>
    private readonly ConcurrentDictionary<string, GivenAnswer> _unspent;

    /// <summary>A turn's authority, as <see cref="Of"/> works it out.</summary>
    private TurnAuthority(string agent, string? policy, ConcurrentDictionary<string, GivenAnswer> unspent)
    {
        Agent = agent;
        Policy = policy;
        _unspent = unspent;
    }

    /// <summary>The agent the turn runs as.</summary>
    public string Agent { get; }

    /// <summary>The host's policy, by its class's name; none when the engine was built without one.</summary>
    public string? Policy { get; }

    /// <summary>
    /// A turn of this engine: as the identity the host set, when it has a name, else as the engine itself, under its
    /// policy, with the person's answers that took effect as it opened.
    /// </summary>
    public static TurnAuthority Of(string engine, IApprovalPolicy? policy, IEnumerable<GivenAnswer> answers)
    {
        var unspent = new ConcurrentDictionary<string, GivenAnswer>(StringComparer.Ordinal);
        foreach (GivenAnswer answer in answers.Where(answer => answer.Approves))
            unspent[answer.Call.CallId] = answer;
        return new TurnAuthority(TurnIdentity.Current?.KnownName ?? engine, policy?.GetType().Name, unspent);
    }

    /// <summary>
    /// Who ran a call in this turn for this principal, and what let it. The call's own approval is spent on it the
    /// first time it is made, even by an attempt the audit then refuses; otherwise the turn's policy let it.
    /// </summary>
    public AuditAttribution TakeAttributionFor(AuditPrincipal principal, FunctionCallContent? call) =>
        new(Agent, principal, TakeAuthorityOver(call));

    /// <summary>Who answered a request in this turn, and what decided the answer.</summary>
    public AuditAttribution AnswerFor(AuditPrincipal principal, GivenAnswer answer) =>
        new(Agent, principal, answer.Authority);

    /// <summary>What let this call run: an approval of it not spent yet, else the turn's policy, else none.</summary>
    private AuditAuthority TakeAuthorityOver(FunctionCallContent? call)
    {
        if (call is not null && TakeApprovalOf(call) is { } answer) return answer.Authority;
        return Policy is null ? AuditAuthority.NoPolicy : AuditAuthority.OfPolicy(Policy);
    }

    /// <summary>
    /// The approval of this very call, spent on the first call made under it, even one the audit then refuses, so the
    /// same call later in the turn runs under the policy. None when there is no approval, or it is already spent.
    /// </summary>
    private GivenAnswer? TakeApprovalOf(FunctionCallContent call)
    {
        if (!_unspent.TryGetValue(call.CallId, out GivenAnswer? answer) || !answer.Lets(call)) return null;
        // Removed only while it is still there, so of the same call run twice at once, only one is let by it.
        return _unspent.TryRemove(KeyValuePair.Create(call.CallId, answer)) ? answer : null;
    }
}
