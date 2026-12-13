using LouisAgent.Abstractions.Sessions;

namespace LouisAgent.Core.Audit.Records.Attribution;

/// <summary>
/// Whom a call was for, as a line keeps it: the kind of caller and its id, as the host named it. A visitor's turn is
/// always a visitor's, whatever its host named, so a visitor never reads as someone with a key.
/// </summary>
/// <param name="Kind">What kind of caller it was.</param>
/// <param name="Id">Who it was, as its host named them; none when no one was named.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed record AuditPrincipal(PrincipalKind Kind, string? Id)
{
    /// <summary>No one was named, so the record says it doesn't know.</summary>
    public static AuditPrincipal Unattributed { get; } = new(PrincipalKind.Unattributed, null);

    /// <summary>
    /// Whom the work is for: a visitor by the day's visitor tag in a visitor's turn, else whom the host named.
    /// </summary>
    public static AuditPrincipal Of(TurnIdentity? identity, TurnPrincipal? named, string? visitor) =>
        (identity, named) switch
        {
            ({ IsVisitor: true }, _) => new AuditPrincipal(PrincipalKind.Visitor, visitor),
            (_, { } host) => new AuditPrincipal(host.Kind, host.Id),
            _ => Unattributed,
        };
}
