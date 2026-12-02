using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Replay;
using LouisAgent.Core.Sessions.Replay;
using LouisAgent.Choices;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Sessions.Requests;

/// <summary>
/// Turns a session's <c>replay</c> and the instance's settings into what the session does with the web, or into the
/// reason it refuses, a 400 before any engine is built. The runner only asks and the API decides (ADR 0029).
/// </summary>
internal static class ReplayResolution
{
    /// <summary>
    /// What the session does with the web, or why it can't open. An eval marks itself by sending <c>replay</c>; with
    /// none the session is left alone, and a recording with no trial writes <c>{run}/{task}</c>.
    /// </summary>
    public static bool TryResolve(CreateSessionRequest? request, WebReplayMode defaultMode, bool keepsRecordings,
        out SessionReplay? replay,
        out string? refusal)
    {
        replay = null;
        refusal = null;
        if (request?.Replay is not { } sent) return true;
        // A live chat is never recorded, so a replay needs the run tag an eval sends.
        if (Clean(request.Run) is not { } run) return Refuse(ApiUserText.ReplayNeedsRunTag, null, out refusal);

        if (!SettingChoice.TryParse(sent.Web, out WebReplayMode? choice))
        {
            var unknown = new UnknownReplayWebHoles(sent.Web!.Trim(),
                string.Join(", ", SettingChoice.Names<WebReplayMode>()));
            return Refuse(ApiUserText.UnknownReplayWeb, unknown, out refusal);
        }

        // The model's answers come from a recording, with its web, so they replay only with web replay.
        var mode = choice ?? defaultMode;
        if (sent.Model && mode != WebReplayMode.Replay)
            return Refuse(ApiUserText.ReplayModelNeedsReplay, null, out refusal);
        if (mode == WebReplayMode.Off) return true;
        if (!keepsRecordings) return Refuse(ApiUserText.ReplayNoRecordings, null, out refusal);

        // A sub-session is sent its parent's trial and keeps it, so a child never works out a key of its own.
        string? of = Clean(sent.Of);
        if (mode == WebReplayMode.Replay && of is null) return Refuse(ApiUserText.ReplayNeedsOf, null, out refusal);
        of ??= Clean(request.Task) is { } task ? $"{run}/{task}" : run;
        replay = new SessionReplay(mode, of, sent.Model);
        return true;
    }

    /// <summary>
    /// The trial a top-level recording starts afresh, so a retried trial doesn't keep its first attempt's asks; null
    /// for a sub-session, which records into its parent's trial and must never clear it.
    /// </summary>
    public static string? FreshTrial(CreateSessionRequest? request, SessionReplay? replay) =>
        replay is { Web: WebReplayMode.Record, Of: { } trial } && Clean(request?.Replay?.Of) is null ? trial : null;

    /// <summary>A value as sent, trimmed; blank is none.</summary>
    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Says no, with the reason the caller answers its 400 with.</summary>
    private static bool Refuse(ApiUserText message, object? values, out string? refusal)
    {
        refusal = MessageText.Format(message, values);
        return false;
    }
}
