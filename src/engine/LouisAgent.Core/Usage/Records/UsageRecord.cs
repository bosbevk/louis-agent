using System.Text.Json.Serialization;

namespace LouisAgent.Core.Usage.Records;

/// <summary>
/// One model request in the usage ledger (Usage spec §4.1). Holds counts, ids, names, timings and the prompt's hash:
/// never prompt text or tool output (F1-S4).
/// </summary>
/// <param name="At">When the request finished.</param>
/// <param name="Round">Model request number within the turn, 1-based (F1-S1).</param>
/// <param name="Purpose">One of <see cref="UsagePurpose"/>.</param>
/// <param name="Host">
/// cli | acp | api | orchestrator, from the host's <see cref="UsageScope"/>; null outside one (F1-S2).
/// </param>
/// <param name="Session">Session id (F1-S2).</param>
/// <param name="Turn">User message number in the session (F1-S2).</param>
/// <param name="Task">For example "fix:e8b0b572223d", set by the caller through the API (F1-S3).</param>
/// <param name="Run">Orchestrator run id, on both the triage and the fix records (F1-S3).</param>
/// <param name="Service">Service the run is fixing (F1-S3).</param>
/// <param name="Model">Model id from the response, falling back to the client's configured model.</param>
/// <param name="Tokens">The four non-overlapping token kinds plus reasoning.</param>
/// <param name="DurationMs">Wall time of the request, from the call to the last streamed update.</param>
/// <param name="Stop">Finish reason (stop, tool_calls, length, …), or "cancelled".</param>
/// <param name="Cost">What the request cost from the price table (F2); null means "price unknown", never free.</param>
/// <param name="Parent">
/// For a sub-session's request, the parent turn, <c>{session}#{turn}</c> (F5); null otherwise.
/// </param>
/// <param name="Requests">
/// How many model requests a <see cref="UsagePurpose.SubSession"/> roll-up stands for (F5); null, meaning one, on every
/// other record, and then left out of its ledger line, so the format of a model request's row is unchanged.
/// </param>
/// <param name="PromptHash">
/// SHA-256, as 64 lowercase hex characters, over the leading system messages, the instructions and the tools of the
/// request as the engine sent it (F18 step 4c, <c>PromptHash.Of</c>). Null, meaning unknown, on a roll-up and on a
/// line written before step 4c, and then left out of its ledger line; never "".
/// </param>
/// <param name="Visitor">
/// For a visitor's request (F7.1), the keyed hash of their address for the day, from the scope's tags; null on every
/// other record, and then left out of its ledger line, so the format of anyone else's row is unchanged.
/// </param>
/// <param name="Cause">
/// Why the turn ran, from the scope's tags; null when its host gave none, and then left out of its ledger line.
/// </param>
public sealed record UsageRecord(
    DateTimeOffset At,
    int Round,
    string Purpose,
    string? Host,
    string? Session,
    int? Turn,
    string? Task,
    string? Run,
    string? Service,
    string? Model,
    UsageTokens Tokens,
    long DurationMs,
    string? Stop,
    UsageCost? Cost = null,
    string? Parent = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? Requests = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? PromptHash = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    bool? CacheHit = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Visitor = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Cause = null)
{
    /// <summary>
    /// Whether a subagent made this request: its cost also reaches the ledger in the roll-up row its parent writes, so
    /// a total beyond the subagent's own session counts it there, once (F7.2). Worked out, not written.
    /// </summary>
    [JsonIgnore]
    public bool IsRolledUpByItsParent => Parent is not null;
}
