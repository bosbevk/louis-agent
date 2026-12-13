namespace LouisAgent.Core.Audit.Records.Attribution;

/// <summary>
/// The authority a call ran under, as a line keeps it: what kind it was, the policy by its class's name when one let
/// it, and the request for approval whose answer let it, when a person's did.
/// </summary>
/// <param name="Kind">What let the call run.</param>
/// <param name="Policy">The host's policy, by its class's name, when a policy let it.</param>
/// <param name="Request">The id of the request for approval whose answer let it, when one did.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed record AuditAuthority(AuthorityKind Kind, string? Policy, string? Request)
{
    /// <summary>An engine built with no policy ran it.</summary>
    public static AuditAuthority NoPolicy { get; } = new(AuthorityKind.NoPolicy, null, null);

    /// <summary>Nothing gated it: no turn was running when it came.</summary>
    public static AuditAuthority Ungated { get; } = new(AuthorityKind.Ungated, null, null);

    /// <summary>The host's policy by this name let it run.</summary>
    public static AuditAuthority OfPolicy(string policy) => new(AuthorityKind.Policy, policy, null);

    /// <summary>
    /// A person's answer to this request for approval decided it: it let a call run, or, on the answer's own line, it
    /// is what they answered.
    /// </summary>
    public static AuditAuthority OfAnswer(string request) => new(AuthorityKind.Answer, null, request);

    /// <summary>
    /// An approval for the rest of the chat, given in answer to this first request, decided it: it let a call like the
    /// one first approved run, or, on the remembered line, it is what answered the call again.
    /// </summary>
    public static AuditAuthority OfRemembered(string firstRequest) =>
        new(AuthorityKind.Remembered, null, firstRequest);
}
