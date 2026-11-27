using System.Text.Json.Serialization;

namespace LouisAgent.Api.Contracts.Budgets;

/// <summary>
/// What a budget's limit covers: one chat, one task, one orchestrator run, or everything in a day or a month, in
/// UTC. Its wire names are .NET's own attribute, as <see cref="BudgetFor"/>'s are.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
public enum BudgetScope
{
    /// <summary>Each chat, on its own.</summary>
    [JsonStringEnumMemberName("session")] Session,

    /// <summary>Each task a caller names through the API, such as a fix.</summary>
    [JsonStringEnumMemberName("task")] Task,

    /// <summary>Each orchestrator run.</summary>
    [JsonStringEnumMemberName("run")] Run,

    /// <summary>Everything in one UTC day.</summary>
    [JsonStringEnumMemberName("day")] Day,

    /// <summary>Everything in one UTC month.</summary>
    [JsonStringEnumMemberName("month")] Month
}
