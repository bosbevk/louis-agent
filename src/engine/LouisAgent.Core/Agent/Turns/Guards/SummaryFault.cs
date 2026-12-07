using LouisAgent.Choices;

namespace LouisAgent.Core.Agent.Turns.Guards;

/// <summary>Why a summary of an oversized result isn't used, as its log line says it.</summary>
internal enum SummaryFault
{
    /// <summary>The model's answer wasn't the record at all.</summary>
    [WireName("not_a_record")] NotARecord,

    /// <summary>The record holds no fact.</summary>
    [WireName("no_facts")] NoFacts,

    /// <summary>A line of the record is empty.</summary>
    [WireName("blank_field")] BlankField,

    /// <summary>
    /// The record speaks to someone instead of reporting the output: a greeting, an answer, a word on itself.
    /// </summary>
    [WireName("speaks")] Speaks,
}
