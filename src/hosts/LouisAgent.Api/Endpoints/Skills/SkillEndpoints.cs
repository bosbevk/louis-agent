using LouisAgent.Api.Endpoints.Routing;

namespace LouisAgent.Api.Endpoints.Skills;

/// <summary>
/// The skills this API owns, for every other host: the approved list, the drafts, a draft's proving, a decision held
/// to a version, a snapshot to run, a reload and a seed upgrade, all behind the agent's key and nothing else: a
/// signed-in person decides through a chat's own route. The work is <c>SkillHandlers</c>'.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
internal static class SkillEndpoints
{
    /// <summary>Adds the skills routes.</summary>
    public static void MapSkills(this IEndpointRouteBuilder routes)
    {
        var handlers = new SkillHandlers();
        // The list is the group's own address, so it is mapped beside the group, with the group's mark.
        routes.MapGet("/skills", handlers.GetApproved).WithAccess(RouteAccess.HostKey);
        var skills = routes.MapGroup("/skills").WithAccess(RouteAccess.HostKey);

        skills.MapPost("/reload", handlers.Reload);
        skills.MapPost("/seed", handlers.Seed);
        skills.MapGet("/drafts", handlers.GetDrafts);
        skills.MapPost("/drafts", handlers.Draft);
        skills.MapGet("/drafts/{name}", handlers.GetDraft);
        skills.MapPost("/drafts/{name}/decide", handlers.Decide);
        skills.MapGet("/{name}/snapshot", handlers.GetSnapshot);
    }
}
