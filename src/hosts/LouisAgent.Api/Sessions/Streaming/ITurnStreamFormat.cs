using System.Net.ServerSentEvents;
using LouisAgent.Core.Sessions.SubSessions;
using LouisAgent.SessionStream;
using Microsoft.Extensions.AI;

namespace LouisAgent.Api.Sessions.Streaming;

/// <summary>
/// The writer of one turn's events. The turn and the session view call only this: a format renders what
/// the turn is in its own shape, and the turn's usage is computed once (<see cref="TurnUsage"/>) and only rendered
/// here.
/// </summary>
public interface ITurnStreamFormat
{
    /// <summary>The turn's start: the toolsets the session loaded and its role.</summary>
    SseItem<string> Start();

    /// <summary>One piece of what the model sent: text, thinking, a tool call or its result.</summary>
    IEnumerable<SseItem<string>> Content(AIContent content);

    /// <summary>Plain text the turn writes itself, outside the model's answer.</summary>
    IEnumerable<SseItem<string>> Text(string text);

    /// <summary>A sub-session's event, nested under the call that opened it.</summary>
    SseItem<string> SubSession(SubSessionEvent sub);

    /// <summary>
    /// One of the site's budgets passed a warning, in the words the chat shows, beside the answer, which goes on.
    /// </summary>
    SseItem<string> Warning(string words);

    /// <summary>
    /// A skill the agent made in this turn, waiting for the person's decision, with what it does and the hash of its
    /// version, which the decision carries back: after any open block is closed.
    /// </summary>
    IEnumerable<SseItem<string>> SkillDrafted(string name, string? description, string? hash);

    /// <summary>The turn's end: its stop reason, and its usage when one was recorded (null otherwise).</summary>
    IEnumerable<SseItem<string>> Stop(string stopReason, TurnUsage? usage);

    /// <summary>
    /// A failed turn: what kind of failure it was, the error, and the usage of the requests made before the failure
    /// when there are any.
    /// </summary>
    IEnumerable<SseItem<string>> Fail(StreamErrorKind kind, string error, TurnUsage? usage);

    /// <summary>
    /// The usage as this format shows it, or null when there is none. The session view shows a session's usage in the
    /// same shape as a turn's, so the format renders it there too: the writer is the one place that knows the shape.
    /// </summary>
    object? RenderUsage(TurnUsage? usage);
}
