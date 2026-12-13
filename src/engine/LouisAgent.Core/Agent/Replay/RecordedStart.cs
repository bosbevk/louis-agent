using System.Text.Json;
using System.Text.Json.Serialization;
using LouisAgent.Core.Sessions.SubSessions;

namespace LouisAgent.Core.Agent.Replay;

/// <summary>
/// What a recording keeps of an asked agent's start: the event's name and the model and effort the agent ran on, so a
/// replay still shows the pair. Its session's id and what it loaded stay out, since a recording is committed.
/// </summary>
/// <param name="Type">The event's name inside its data.</param>
/// <param name="Message">The model and effort the asked agent ran on.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0041-json-through-records-by-hand-only-for-bytes.md">ADR 0041: JSON through records</seealso>
internal sealed record RecordedStart(string Type, RecordedStart.ModelAndEffort Message)
{
    /// <summary>The stream's own snake_case, a word the start leaves out left out here too.</summary>
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>The start as a recording keeps it, under the same call and agent, with only what this names.</summary>
    public static SubSessionEvent Of(SubSessionEvent start)
    {
        var kept = JsonSerializer.Deserialize<RecordedStart>(start.Data, Options)!;
        return start with { Data = JsonSerializer.Serialize(kept, Options) };
    }

    /// <summary>The two words of the pair the asked agent ran on, each none when the start names none.</summary>
    internal sealed record ModelAndEffort(string? Model, string? Effort);
}
