using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Door;
using LouisAgent.Api.Messages.Holes.Sessions;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Core.Logging;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LouisAgent.Api.Endpoints.Sessions;

/// <summary>
/// What the sessions' routes answer when they have no session to work on: a chat that isn't there, one that can't be
/// opened right now, and a new one this host can't open.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
internal static class SessionErrors
{
    /// <summary>The API's log, for the reason a visitor isn't told.</summary>
    private static readonly ILogger Log = AgentLogging.LoggerFactory.CreateLogger("LouisAgent.Api.Sessions");

    /// <summary>
    /// The error for a look-up that gave no session: a 503 with the reason for a chat that can't be opened right now,
    /// else the 404.
    /// </summary>
    public static JsonHttpResult<ApiError> For(FoundSession found, string id) =>
        found.WhyNotNow is { } reason ? ApiErrors.Unavailable(reason) : Unknown(id);

    /// <summary>The 404 for a chat that isn't there for this caller.</summary>
    public static JsonHttpResult<ApiError> Unknown(string id)
    {
        var unknown = new UnknownSessionHoles(id);
        return ApiErrors.NotFound(MessageText.Format(ApiUserText.UnknownSession, unknown));
    }

    /// <summary>
    /// The 400 for a new chat this host can't open, in words this caller may read; a reason they aren't told goes to
    /// the log.
    /// </summary>
    public static JsonHttpResult<ApiError> NotOpened(string reason, SessionCaller caller)
    {
        if (caller.IsAnonymous)
        {
            var notOpened = new VisitorChatNotOpenedHoles(reason);
            Log.Log(LogLevel.Warning, ApiLogMessage.VisitorChatNotOpened, notOpened, tag: "API");
        }

        return ApiErrors.BadRequest(caller.DescribeRefusal(reason, ApiUserText.NewChatNotOpened));
    }
}
