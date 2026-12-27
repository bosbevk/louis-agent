using System.Text.Json.Serialization;

namespace LouisAgent.Accounts.Contracts.Operators;

/// <summary>
/// How far somebody who runs the host is with their sign-in. Only they are ever told, and only at the address of the
/// operator's product.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
[JsonConverter(typeof(JsonStringEnumConverter<OperatorState>))]
public enum OperatorState
{
    /// <summary>Signed in with a second step not long ago: the operator's routes answer them.</summary>
    [JsonStringEnumMemberName("ready")] Ready,

    /// <summary>
    /// Signed in without a second step, or with one that is too old: the operator's routes answer once they sign in
    /// again with one.
    /// </summary>
    [JsonStringEnumMemberName("second-step-needed")] SecondStepNeeded
}
