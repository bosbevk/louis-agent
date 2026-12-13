namespace LouisAgent.Abstractions.Sessions;

/// <summary>
/// What kind of caller a turn is for, as its host knows it: no one it can name, a visitor let in without a key, a key
/// several people share, an account, or the person at the machine the host runs on.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum PrincipalKind
{
    /// <summary>The host named no one, so the record says it doesn't know.</summary>
    Unattributed,

    /// <summary>Someone let in without a key, known only by the day's keyed visitor tag.</summary>
    Visitor,

    /// <summary>A key several people or programs share: a credential, never a person.</summary>
    SharedKey,

    /// <summary>An account, by its tenant and its user.</summary>
    Account,

    /// <summary>The person at the machine the host runs on, as a console or an editor beside it knows them.</summary>
    PersonAtThisMachine,
}
