using System.Text.Json.Serialization;

namespace LouisAgent.Api.Contracts.Budgets.Asks;

/// <summary>
/// Where an ask to go on past an ask budget stands (F7.3): waiting for the owner, approved, or refused. Its wire names
/// are .NET's own attribute, as a budget's choices' are.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum BudgetAskAnswer
{
    /// <summary>Asked, and the owner hasn't answered.</summary>
    [JsonStringEnumMemberName("waiting")] Waiting,

    /// <summary>The owner said yes, or it was the owner's own chat: the chat may go on.</summary>
    [JsonStringEnumMemberName("approved")] Approved,

    /// <summary>The owner said no: the chat stays at its limit.</summary>
    [JsonStringEnumMemberName("refused")] Refused
}
