using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Config;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Door;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.SessionStream.Wire.Requests;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LouisAgent.Api.Sessions.Requests;

/// <summary>
/// Holds a visitor's chat to the door's limits, the messages it takes and how long each may be. A caller with the key
/// or a sign-in, and a chat no visitor opened, are held to neither.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0099-the-guide-answers-without-a-sign-in-within-a-cap.md">ADR 0099: the guide answers without a sign-in, within a cap</seealso>
internal static class VisitorLimits
{
    /// <summary>
    /// Why this message goes no further, in words a visitor reads: a 429 once the chat has had its messages, a 413 for
    /// one that is too long; none when it may go on.
    /// </summary>
    public static JsonHttpResult<ApiError>? RefusalFor(AgentSession session, SessionCaller caller,
        SendMessageRequest request, OpenDoorOptions door)
    {
        if (!session.FromAVisitor || !caller.IsAnonymous) return null;
        // The chat's own count, which the store brings back, so a restart or another caller never begins it again.
        if (session.Turns >= door.MessagesPerChat)
        {
            var full = new VisitorChatFullHoles(door.MessagesPerChat);
            return ApiErrors.LimitReached(MessageText.Format(ApiUserText.VisitorChatFull, full));
        }

        if (request.CountCharacters(session.Limits) <= door.MessageCharacters) return null;
        return ApiErrors.TooLarge(MessageText.Format(ApiUserText.VisitorMessageTooLong));
    }
}
