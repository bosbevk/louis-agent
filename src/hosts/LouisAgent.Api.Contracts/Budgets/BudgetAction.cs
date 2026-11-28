using System.Text.Json.Serialization;

namespace LouisAgent.Api.Contracts.Budgets;

/// <summary>
/// What a budget does when its limit is reached: say so and go on, ask the person whether to go on, or stop before
/// the next request. Its wire names are .NET's own attribute, as <see cref="BudgetFor"/>'s are.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum BudgetAction
{
    /// <summary>Says the limit is reached, and goes on.</summary>
    [JsonStringEnumMemberName("warn")] Warn,

    /// <summary>Asks the person whether to go on with more.</summary>
    [JsonStringEnumMemberName("ask")] Ask,

    /// <summary>Sends no further request.</summary>
    [JsonStringEnumMemberName("stop")] Stop
}
