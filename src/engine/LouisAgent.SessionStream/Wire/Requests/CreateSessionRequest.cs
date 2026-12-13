using System.Text.Json.Serialization;

namespace LouisAgent.SessionStream.Wire.Requests;

/// <summary>
/// What you send to open a session: its toolsets, its role, the model it runs on as a model word and an effort word,
/// who answers, where the user is, and tags for the usage ledger, kept short and printable. Depth is 1 when another
/// agent opens it as a sub-session, 2 for a lookup agent; <c>default_pair_only</c>, sent only when true, holds the
/// session and every agent it asks to the host's default pair.
/// </summary>
/// <remarks>
/// Data Transfer Object (Fowler, PoEAA), shared: the API reads it, and core's sub-sessions and the browser write it,
/// so a renamed field breaks every one of them at compile time instead of on the wire. It holds only
/// the data; how the API reads a field (trimmed, parsed, checked) stays in the API.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0041-json-through-records-by-hand-only-for-bytes.md">ADR 0041: JSON through records</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0117-one-address-for-every-agent-call.md">ADR 0117: one address for every agent call</seealso>
public sealed record CreateSessionRequest(
    string? Task,
    string? Run,
    string? Service,
    List<string>? Toolsets = null,
    int Depth = 0,
    string? Parent = null,
    string? Location = null,
    [property: JsonPropertyName("time_zone")]
    string? TimeZone = null,
    string? Model = null,
    string? Effort = null,
    string? Tool = null,
    string? Role = null,
    string? Stream = null,
    ReplayRequest? Replay = null,
    string? Identity = null,
    [property: JsonPropertyName("default_pair_only")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    bool DefaultPairOnly = false)
{
    /// <summary>The caller's UUID on an idempotent peer session create.</summary>
    public const string OperationHeader = "X-Session-Operation";
}
