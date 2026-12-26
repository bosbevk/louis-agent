using System.Text.Json;
using LouisAgent.Choices;

namespace LouisAgent.SessionStream;

/// <summary>One event of a session's stream: its SSE event name as sent, and its JSON as sent.</summary>
public abstract record SessionEvent(string Type, JsonElement Data)
{
    /// <summary>
    /// An event from a type and its JSON, mapped as the reader maps one: for an event kept as data (a stored run's
    /// lines) rather than read from a stream.
    /// </summary>
    public static SessionEvent From(string type, JsonElement data) => SessionEventMapper.Map(type, data);
}

/// <summary>
/// The turn's start: the toolsets the session opened with and the role it runs as, read from the message's toolsets
/// and session_role.
/// </summary>
public sealed record MessageStarted(JsonElement Data, IReadOnlyList<string> Toolsets, string? Role)
    : SessionEvent("message_start", Data)
{
    /// <summary>The session the turn is answered on, which an asked agent's start names; none when none is.</summary>
    public string? SessionId => TextOfMessage("session_id");

    /// <summary>The model word of the pair the session runs on; none when the start names none.</summary>
    public string? Model => TextOfMessage("model");

    /// <summary>The effort word of the pair the session runs on; none when the start names none.</summary>
    public string? Effort => TextOfMessage("effort");

    /// <summary>A text property of the start's message; none when it is missing or isn't text.</summary>
    private string? TextOfMessage(string name) =>
        Data.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object &&
        message.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

/// <summary>A block of the answer begins: text, thinking, or a tool call.</summary>
public sealed record ContentBlockStarted(JsonElement Data) : SessionEvent("content_block_start", Data);

/// <summary>A piece of the open block: some text, some thinking, or part of a tool call's input.</summary>
public sealed record ContentBlockDelta(JsonElement Data) : SessionEvent("content_block_delta", Data);

/// <summary>The open block is done.</summary>
public sealed record ContentBlockStopped(JsonElement Data) : SessionEvent("content_block_stop", Data);

/// <summary>The turn's end in numbers: why it stopped, and what it used.</summary>
public sealed record MessageDelta(JsonElement Data) : SessionEvent("message_delta", Data);

/// <summary>The turn is over.</summary>
public sealed record MessageStopped(JsonElement Data) : SessionEvent("message_stop", Data);

/// <summary>A subagent's event, nested: <see cref="Inner"/> is what the subagent sent.</summary>
public sealed record SubSessionStreamed(JsonElement Data, string ToolUseId, SessionEvent Inner)
    : SessionEvent("sub_session", Data)
{
    /// <summary>The address of the agent that was asked; none when the event names none.</summary>
    public string? Agent =>
        Data.TryGetProperty("agent", out var agent) && agent.ValueKind == JsonValueKind.String
            ? agent.GetString()
            : null;
}

/// <summary>
/// A failed turn's error: the message, and what kind of failure it was; no kind when the event names none this reader
/// knows.
/// </summary>
public sealed record ErrorReported(JsonElement Data) : SessionEvent("error", Data)
{
    /// <summary>
    /// The failure's kind, read once from <c>error.type</c>; none for a type this reader doesn't know.
    /// </summary>
    public StreamErrorKind? Kind => KindOf(Data);

    /// <summary>The kind an error event's data names, if it names one this reader knows.</summary>
    /// <remarks>Guard clauses: each shape that names no kind returns first, so the parse is the last step.</remarks>
    private static StreamErrorKind? KindOf(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object) return null;
        if (!data.TryGetProperty("error", out var error) || error.ValueKind != JsonValueKind.Object) return null;
        if (!error.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String) return null;

        return SettingChoice.TryParse(type.GetString(), out StreamErrorKind? kind) ? kind : null;
    }
}

/// <summary>
/// One of the site's budgets passed a warning on the way to its limit: the words the chat shows, while the answer goes
/// on.
/// </summary>
public sealed record BudgetWarned(JsonElement Data) : SessionEvent("budget_warning", Data)
{
    /// <summary>The warning's words, as the chat shows them; none when the event carries none.</summary>
    public string? Message =>
        Data.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String
            ? message.GetString()
            : null;
}

/// <summary>
/// The requests a person's new message wrote over: their set wasn't whole, so the engine rejected every request of it,
/// an answered one too, and nothing from it ran. It comes before anything else of the turn.
/// </summary>
public sealed record ApprovalsWrittenOver(JsonElement Data) : SessionEvent("approvals_written_over", Data)
{
    /// <summary>Each written-over request's id, in the order asked; none when the event carries none.</summary>
    public IReadOnlyList<string> RequestIds =>
        Data.TryGetProperty("request_ids", out var ids) && ids.ValueKind == JsonValueKind.Array
            ? [.. ids.EnumerateArray().Where(id => id.ValueKind == JsonValueKind.String).Select(id => id.GetString()!)]
            : [];
}

/// <summary>
/// The agent wants to make a call the host asks about first: the request's id the person answers by, the call's id,
/// the tool's name and what it would be called with. The call waits, unrun, until the person answers.
/// </summary>
public sealed record ApprovalRequested(JsonElement Data) : SessionEvent("approval_request", Data)
{
    /// <summary>The id the person's answer names; none when the event carries none.</summary>
    public string? RequestId => Text("request_id");

    /// <summary>The id of the call that waits.</summary>
    public string? ToolUseId => Text("tool_use_id");

    /// <summary>The tool the call is to.</summary>
    public string? Name => Text("name");

    /// <summary>What the tool would be called with; undefined when the event carries none.</summary>
    public JsonElement Input => Data.TryGetProperty("input", out var input) ? input : default;

    /// <summary>The call is asked about every time, so it takes a yes for this once, or a no.</summary>
    public bool EachTime => Data.TryGetProperty("each_time", out var each) && each.ValueKind == JsonValueKind.True;

    /// <summary>The event's text under this name; none when it carries no text there.</summary>
    private string? Text(string name) =>
        Data.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}

/// <summary>
/// The agent made a skill in this turn, and it waits for the person's decision: its name and what it does, for the
/// card that asks.
/// </summary>
public sealed record SkillDrafted(JsonElement Data) : SessionEvent("skill_drafted", Data)
{
    /// <summary>The skill's name, which the decision names; none when the event carries none.</summary>
    public string? Name => Data.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
        ? name.GetString()
        : null;

    /// <summary>What the skill does, as its maker wrote it; none when the event carries none.</summary>
    public string? Description =>
        Data.TryGetProperty("description", out var description) && description.ValueKind == JsonValueKind.String
            ? description.GetString()
            : null;

    /// <summary>The hash of the version announced, which a decision about it carries; none when none is.</summary>
    public string? Hash => Data.TryGetProperty("hash", out var hash) && hash.ValueKind == JsonValueKind.String
        ? hash.GetString()
        : null;
}

/// <summary>A type the reader doesn't know yet: kept, never dropped.</summary>
public sealed record UnknownEvent(string EventType, JsonElement Data) : SessionEvent(EventType, Data);
