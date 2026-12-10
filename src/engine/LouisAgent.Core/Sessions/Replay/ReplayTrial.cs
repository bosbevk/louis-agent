using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Messages;
using LouisAgent.Core.Sessions.Messages;

namespace LouisAgent.Core.Sessions.Replay;

/// <summary>
/// The trial this flow records into or replays from, or null when the session's web is off or unset.
/// </summary>
public sealed record ReplayTrial(WebReplayMode Mode, string Of)
{
    public static ReplayTrial? Current => SessionReplay.Current switch
    {
        null or { Web: WebReplayMode.Off } => null,
        { Of: { } of } replay => new ReplayTrial(replay.Web, of),
        { } replay => throw new InvalidOperationException(MessageText.Format(SessionErrorMessage.NeedsTrial,
            new { Mode = replay.Web })),
    };

    public bool Replaying => Mode == WebReplayMode.Replay;

    /// <summary>
    /// The trial a call is played back from when the model is replayed too, so nothing that call would read is asked
    /// again; none when the flow records, replays only the web, or has no trial.
    /// </summary>
    public static ReplayTrial? PlayingBackTheModel =>
        Current is { Replaying: true } trial && SessionReplay.Current is { Model: true } ? trial : null;
}
