using System.Text.Json.Serialization;

namespace LouisAgent.Api.Contracts.Budgets;

/// <summary>
/// Who a budget is for: everyone the host serves, the site's visitors together, or each visitor on their own. A
/// tenant joins the list when tenants come (F43). Its wire names are .NET's own attribute, which <c>[WireName]</c> is
/// underneath, so the contracts reference nothing and <c>.Wire()</c> and <c>SettingChoice</c> still read them.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum BudgetFor
{
    /// <summary>Every request the host makes, a visitor's, an admin's and an eval's alike.</summary>
    [JsonStringEnumMemberName("everyone")] Everyone,

    /// <summary>The requests of the sessions the open door let in, all of them together.</summary>
    [JsonStringEnumMemberName("visitors")] Visitors,

    /// <summary>Each visitor's own requests, known by the day's hash of their address.</summary>
    [JsonStringEnumMemberName("each-visitor")] EachVisitor
}
