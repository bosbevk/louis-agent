using System.Text.Json.Serialization;

namespace LouisAgent.Core.Audit.Records;

/// <summary>
/// One line of the audit record: a tool call starting or ending, which call it is and what became of it. It holds no
/// argument and no result, only what names the call.
/// </summary>
/// <param name="Operation">The id that pairs a call's start with its end, made when the call begins.</param>
/// <param name="Call">The model's id for the call, when a model asked for it.</param>
/// <param name="Tool">The tool's name.</param>
/// <param name="Effect">What the tool says it does to the world.</param>
/// <param name="Stage">Whether the call is starting or has ended.</param>
/// <param name="Outcome">What became of the call, on its end; null on its start.</param>
/// <param name="Session">The session the call ran in, when there is one.</param>
/// <param name="Turn">The user message number in that session.</param>
/// <param name="Host">The host the call ran in: cli, acp, api, mcp or orchestrator.</param>
/// <param name="At">When the line was written, in UTC.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
public sealed record AuditEvent(
    string Operation,
    string? Call,
    string Tool,
    AuditEffect Effect,
    AuditStage Stage,
    AuditOutcome? Outcome,
    string? Session,
    int? Turn,
    string? Host,
    DateTimeOffset At)
{
    /// <summary>
    /// The id of the writer that wrote the line, which recovery asks whether it is alive. The sink sets it from its
    /// store, so a caller never names one.
    /// </summary>
    public string Writer { get; init; } = "";

    /// <summary>This start's end when what became of the call can't be known, as recovery writes it.</summary>
    public AuditEvent UnknownEnd(DateTimeOffset at) =>
        this with
        {
            Stage = AuditStage.Ended,
            Outcome = AuditOutcome.Unknown,
            At = at
        };

    /// <summary>The recording a played-back call was answered from; left out of every other line.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Recording { get; init; }
}
