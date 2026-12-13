using LouisAgent.Api.Sessions.Streaming.Claude;
using LouisAgent.Core.Config.Models;

namespace LouisAgent.Api.Sessions.Streaming;

/// <summary>
/// A session's format, made for each turn and for its view: the choice the session made, kept for its lifetime.
/// </summary>
internal static class StreamFormats
{
    /// <summary>The format the session chose, writing turns for this session, its toolsets, role and pair.</summary>
    public static ITurnStreamFormat Create(StreamFormat format, string sessionId, IReadOnlyList<string>? toolsets,
        string? role, ModelPair? pair = null) => format switch
        {
            StreamFormat.Claude => new ClaudeStreamFormat(sessionId, toolsets, role, pair),
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };
}
