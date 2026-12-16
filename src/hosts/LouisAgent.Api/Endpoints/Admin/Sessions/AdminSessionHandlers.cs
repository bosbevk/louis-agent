using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Api.Endpoints.Sessions;
using LouisAgent.Api.Sessions;
using MarkAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.NoContent,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.Api.Endpoints.Admin.Sessions;

/// <summary>
/// Lets the admin's own browser say a session it opened is theirs, so the overview's latest talks can tell
/// the admin's talks from visitors'. It sits behind the admin key, so a visitor can't mark anything.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0051-flat-conditionals-and-named-endpoints.md">ADR 0051: flat conditionals and named endpoints</seealso>
internal static class AdminSessionHandlers
{
    /// <summary>Hangs the route on the admin group, so the admin key covers it.</summary>
    public static void MapAdminSessions(this RouteGroupBuilder admin) =>
        admin.MapPost("/sessions/{id}/mine", MarkMine);

    /// <summary>
    /// Marks the session as the admin's: 404 for one the API doesn't have, 503 for one that can't be opened right now.
    /// </summary>
    public static async Task<MarkAnswer> MarkMine(string id, AgentSessions sessions)
    {
        // The admin's key reaches every chat.
        var found = await sessions.GetAsync(id, SessionCaller.Operator);
        if (found.Session is not { } session) return SessionErrors.For(found, id);

        session.MarkFromTheAdmin();
        return TypedResults.NoContent();
    }
}
