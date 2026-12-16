using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Sessions;
using LouisAgent.Api.Sessions.Owners;
using Microsoft.AspNetCore.Http.HttpResults;

namespace LouisAgent.Api.Endpoints.Sessions;

/// <summary>What every route that takes a chat's id answers when it has no session to work on.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
internal static class SessionErrors
{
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
}
