using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Endpoints.Routing;

namespace LouisAgent.Api.Endpoints.Git.Commits;

/// <summary>
/// The commit routes: create a commit, read the commit log across all branches and one commit's diff. The work is
/// <c>GitCommitsHandlers</c>'.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
internal static class GitCommitsEndpoints
{
    /// <summary>Adds the commit routes, which run git within the API's limits.</summary>
    public static void MapGitCommits(this IEndpointRouteBuilder routes)
    {
        var git = new GitRunner(routes.ServiceProvider.GetRequiredService<ApiLimits>());
        var handlers = new GitCommitsHandlers(git);

        var commits = routes.MapGroup("/git").WithCallers(RouteCallers.Operator);
        commits.MapPost("/commits", handlers.Commit);
        commits.MapGet("/commits", handlers.GetCommits);
        commits.MapGet("/commits/{sha}", handlers.GetCommit);
    }
}
