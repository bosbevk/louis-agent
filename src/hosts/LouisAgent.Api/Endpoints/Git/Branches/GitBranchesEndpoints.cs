using LouisAgent.Abstractions.Tenancy.Routes;
using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Endpoints.Routing;

namespace LouisAgent.Api.Endpoints.Git.Branches;

/// <summary>
/// The Branches tab's routes: every branch with how far it is ahead of the checked-out branch, a branch's diff,
/// merging a branch into the checked-out one, and deleting a merged branch. Branch names are only accepted if they
/// exist. Nothing here pushes; the work is <c>GitBranchesHandlers</c>'.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
internal static class GitBranchesEndpoints
{
    /// <summary>Adds the branch routes, which run git within the API's limits.</summary>
    public static void MapGitBranches(this IEndpointRouteBuilder routes)
    {
        var git = new GitRunner(routes.ServiceProvider.GetRequiredService<ApiLimits>());
        var handlers = new GitBranchesHandlers(git);

        var branches = routes.MapGroup("/git").WithCallers(RouteCallers.Operator);
        branches.MapGet("/branches", handlers.GetBranches);
        branches.MapGet("/branches/{**name}", handlers.GetBranch);
        branches.MapPost("/merge", handlers.Merge);
        // Only merged branches: git branch -d refuses to delete unmerged work.
        branches.MapDelete("/branches/{**name}", handlers.DeleteBranch);
    }
}
