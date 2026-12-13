using System.Text.Json.Serialization;
using LouisAgent.Core.Sessions.SubSessions;

namespace LouisAgent.Core.Sessions.Replay.Store;

/// <summary>
/// One ask in a trial's index (<c>trials/{safe name}.jsonl</c>, one snake_case JSON line each): the seam and key that
/// were asked, when, and either the hash of the answer file that answered or the error's text, never both. A missing
/// hash is null, never an empty string.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0007-measure-every-request.md">ADR 0007: measure every request</seealso>
public sealed record ReplayIndexLine(
    string Trial,
    ReplayKind Kind,
    string Key,
    DateTimeOffset At,
    string? Hash,
    string? Error)
{
    /// <summary>The ask this line answers.</summary>
    [JsonIgnore]
    public ReplayAsk Ask => new(Kind, Key);

    /// <summary>
    /// The starts of the sessions the asked call opened, beside its answer; absent from the line when it opened none.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SubSessionEvent>? SubSessionStarts { get; init; }
}
