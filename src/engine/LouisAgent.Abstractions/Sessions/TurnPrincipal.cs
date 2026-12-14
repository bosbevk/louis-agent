namespace LouisAgent.Abstractions.Sessions;

/// <summary>
/// Whom a turn is for, as its host names it: a kind of caller and an opaque id, which the audit record keeps on every
/// line. A host sets it from its authenticated caller, never from what the model or the screen says, around each turn
/// and around each <c>AnswerApproval</c>; under a host that sets neither, every line but a visitor's says unattributed.
/// </summary>
/// <remarks>
/// Ambient context, held in an <see cref="AsyncLocal{T}"/> as <see cref="TurnIdentity"/> is: the host sets it around
/// the work, and the engine reads it where a line is written, so no tool's arguments and no model carry it. None
/// outside a host's scope.
/// </remarks>
/// <param name="Kind">What kind of caller it is.</param>
/// <param name="Id">
/// Who it is, opaque to the engine: an account's names its tenant and its user, and a shared key's names the key,
/// never a person.
/// </param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0088-a-tenant-on-every-account.md">ADR 0088: a tenant on every account, resolved from the host name</seealso>
public sealed record TurnPrincipal(PrincipalKind Kind, string Id)
{
    private static readonly AsyncLocal<TurnPrincipal?> CurrentPrincipal = new();

    /// <summary>Whom the running work is for; none when its host named no one.</summary>
    public static TurnPrincipal? Current => CurrentPrincipal.Value;

    /// <summary>
    /// The person at the machine the host runs on, named by the operating-system account it runs as: whom a console
    /// or an editor beside the host works for.
    /// </summary>
    public static TurnPrincipal ForThisMachine() => new(PrincipalKind.PersonAtThisMachine, Environment.UserName);

    /// <summary>Runs what follows for this principal, until the scope ends and the one before comes back.</summary>
    public static IDisposable Use(TurnPrincipal? principal)
    {
        var previous = CurrentPrincipal.Value;
        CurrentPrincipal.Value = principal;
        return new Restore(previous);
    }

    /// <summary>Puts the principal before back.</summary>
    private sealed class Restore(TurnPrincipal? previous) : IDisposable
    {
        /// <summary>The scope ends.</summary>
        public void Dispose() => CurrentPrincipal.Value = previous;
    }
}
