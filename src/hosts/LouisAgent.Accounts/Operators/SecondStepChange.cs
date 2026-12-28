using System.Text.Json.Serialization;

namespace LouisAgent.Accounts.Operators;

/// <summary>
/// What is done to a person's second step. A route that can change one carries it as its mark, and the log says it of
/// an operator's account.
/// </summary>
internal enum SecondStepChange
{
    /// <summary>
    /// Nothing yet: the route tells or readies what a change needs, or the request's body says which it is.
    /// </summary>
    [JsonStringEnumMemberName("none")] None,

    /// <summary>The code from the app was turned on.</summary>
    [JsonStringEnumMemberName("code-turned-on")] CodeTurnedOn,

    /// <summary>The code from the app was turned off, its key and its recovery codes with it.</summary>
    [JsonStringEnumMemberName("code-turned-off")] CodeTurnedOff,

    /// <summary>A new set of recovery codes took the place of the old one.</summary>
    [JsonStringEnumMemberName("recovery-codes-renewed")] RecoveryCodesRenewed,

    /// <summary>A recovery code signed the person in.</summary>
    [JsonStringEnumMemberName("recovery-code-used")] RecoveryCodeUsed,

    /// <summary>A passkey was put on the account.</summary>
    [JsonStringEnumMemberName("passkey-added")] PasskeyAdded,

    /// <summary>A passkey was taken off the account.</summary>
    [JsonStringEnumMemberName("passkey-removed")] PasskeyRemoved
}
