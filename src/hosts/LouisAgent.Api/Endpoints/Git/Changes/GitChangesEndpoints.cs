using LouisAgent.Api.Config.Limits;

namespace LouisAgent.Api.Endpoints.Git.Changes;

/// <summary>
/// A small git interface for the web app: see what changed, read each diff, then stage, unstage or discard. git runs
/// without a shell and every path goes through the agent's workspace checks; pushing is left to the user. The work is
/// <c>GitChangesHandlers</c>'.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
internal static class GitChangesEndpoints
{
    /// <summary>Adds the changes routes, which run git within the API's limits.</summary>
    public static void MapGitChanges(this IEndpointRouteBuilder routes)
    {
        var git = new GitRunner(routes.ServiceProvider.GetRequiredService<ApiLimits>());
        var handlers = new GitChangesHandlers(git);

        routes.MapGet("/git/status", handlers.GetStatus);
        routes.MapGet("/git/diff", handlers.GetDiff);
        routes.MapPost("/git/stage", handlers.Stage);
        routes.MapPost("/git/unstage", handlers.Unstage);
        routes.MapPost("/git/discard", handlers.Discard);
    }
}
