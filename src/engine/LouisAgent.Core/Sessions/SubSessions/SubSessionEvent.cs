using System.Text.Json.Serialization;

namespace LouisAgent.Core.Sessions.SubSessions;

/// <summary>
/// One event of a sub-session's stream: the asked agent's thinking, text, tool calls and results, and its usage, as
/// the peer streamed them, tagged with the <c>AskAgent</c> call that opened it. For showing the work; the model only
/// gets the final answer.
/// </summary>
/// <param name="ToolUseId">The model's id for the call that opened the sub-session.</param>
/// <param name="Agent">The asked agent.</param>
/// <param name="Type">The event's SSE name.</param>
/// <param name="Data">The event's JSON.</param>
public sealed record SubSessionEvent(string? ToolUseId, string Agent, string Type, string Data)
{
    /// <summary>The SSE name a session's stream opens with.</summary>
    private const string StartType = "message_start";

    /// <summary>Whether this is the sub-session's start, which names the model and effort the asked agent runs on.</summary>
    [JsonIgnore]
    public bool IsStart => Type == StartType;
}
