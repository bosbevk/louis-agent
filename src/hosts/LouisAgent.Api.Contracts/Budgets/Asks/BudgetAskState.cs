using System.Text.Json.Serialization;

namespace LouisAgent.Api.Contracts.Budgets.Asks;

/// <summary>
/// Where a chat stands at its ask budgets (F7.3), as the chat shows it: nothing to ask, waiting for the site's owner,
/// refused, or free to go on. Its wire names are .NET's own attribute, as an ask's answer's are.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum BudgetAskState
{
    /// <summary>No ask budget stops the chat, and nothing was approved for it.</summary>
    [JsonStringEnumMemberName("none")] None,

    /// <summary>A visitor's chat is stopped, and the site's owner hasn't answered.</summary>
    [JsonStringEnumMemberName("waiting")] Waiting,

    /// <summary>The site's owner said no, so the chat stays at its limit.</summary>
    [JsonStringEnumMemberName("refused")] Refused,

    /// <summary>
    /// The chat may go on: the owner's own chat at its limit, which going on grants, or a visitor's the owner
    /// approved.
    /// </summary>
    [JsonStringEnumMemberName("go_on")] GoOn
}
