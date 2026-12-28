using System.Text.Json.Serialization;

namespace LouisAgent.Accounts.Contracts.Refusals;

/// <summary>
/// The refusals of our own that a page acts on, by the name they carry in the answer: under <c>errors</c>, as
/// Identity's rules do, or as the <c>detail</c>, as its sign-in's words do. They are spelled as Identity's codes are.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0043-repeated-names-are-enums.md">ADR 0043: repeated names are enums</seealso>
public enum AccountRefusal
{
    /// <summary>
    /// A 400, under <c>errors</c>: an operator's sign-in did no second step, or did it too long ago, for this change.
    /// </summary>
    [JsonStringEnumMemberName("SecondStepNeeded")] SecondStepNeeded,

    /// <summary>
    /// A 404, as the <c>detail</c>: the host has accounts, and no product of its at the address it was asked at.
    /// </summary>
    [JsonStringEnumMemberName("NoProductHere")] NoProductHere
}
