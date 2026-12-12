using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Pairs;
using LouisAgent.Api.Sessions.Streaming;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Sessions;
using LouisAgent.SessionStream.Wire.Requests;

namespace LouisAgent.Api.Sessions.Requests;

/// <summary>
/// How the API reads a request to open a session: the role and identity trimmed, the stream format and the pair
/// parsed, where the user is, and the tags checked before anything is built.
/// </summary>
/// <remarks>
/// Extension methods over the shared <see cref="CreateSessionRequest"/>: the record is the wire's and holds only data,
/// while these reads need the API's own types (the stream format, the user's place), so they stay here and the
/// callers read <c>request.RoleOrNull()</c>.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0024-choices-are-enums.md">ADR 0024: choices are enums</seealso>
internal static class CreateSessionRequestReading
{
    /// <summary>The role asked for, trimmed; none sent is the default voice.</summary>
    public static string? RoleOrNull(this CreateSessionRequest request) =>
        string.IsNullOrWhiteSpace(request.Role) ? null : request.Role.Trim();

    /// <summary>The identity asked for, trimmed; none sent is the host's first.</summary>
    public static string? IdentityOrNull(this CreateSessionRequest request) =>
        string.IsNullOrWhiteSpace(request.Identity) ? null : request.Identity.Trim();

    /// <summary>
    /// The format asked for with <c>stream</c>: Claude when none is sent; null for a name we don't know (the 400).
    /// </summary>
    public static StreamFormat? StreamFormatOrNull(this CreateSessionRequest request) =>
        SettingChoice.TryParse(request.Stream, out StreamFormat? format) ? format ?? StreamFormat.Claude : null;

    /// <summary>
    /// The pair asked for with <c>model</c> and <c>effort</c>, none when neither is sent; half a pair or an effort that
    /// isn't one of ours is refused, naming the effort words.
    /// </summary>
    public static bool TryReadPair(this CreateSessionRequest? request, out ModelPair? pair, out string? refusal)
    {
        pair = null;
        refusal = null;
        if (request is null || (string.IsNullOrWhiteSpace(request.Model) && string.IsNullOrWhiteSpace(request.Effort)))
            return true;
        if (ModelPair.TryParse(request.Model, request.Effort, out pair)) return true;

        var unreadable = new PairUnreadableHoles(string.Join(", ", SettingChoice.Names<ThinkingEffort>()));
        refusal = MessageText.Format(ApiUserText.PairUnreadable, unreadable);
        return false;
    }

    /// <summary>Where the user is: their location when they shared it, their time zone when sent.</summary>
    public static UserPlace? Place(this CreateSessionRequest request) =>
        string.IsNullOrWhiteSpace(request.Location) && string.IsNullOrWhiteSpace(request.TimeZone)
            ? null
            : new UserPlace(string.IsNullOrWhiteSpace(request.Location) ? null : request.Location.Trim(),
                string.IsNullOrWhiteSpace(request.TimeZone) ? null : request.TimeZone.Trim());

    /// <summary>
    /// The first tag longer than the host's tag length, or that holds control characters, by its name; none when all
    /// are fine.
    /// </summary>
    public static string? InvalidTag(this CreateSessionRequest request, ApiLimits limits) =>
        new[]
            {
                ("task", request.Task), ("run", request.Run), ("service", request.Service),
                ("parent", request.Parent), ("location", request.Location), ("replay.of", request.Replay?.Of)
            }
            .FirstOrDefault(t => t.Item2 is { } value && (value.Length > limits.TagLength || value.Any(char.IsControl)))
            .Item1;
}
