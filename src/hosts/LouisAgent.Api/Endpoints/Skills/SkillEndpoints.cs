namespace LouisAgent.Api.Endpoints.Skills;

/// <summary>
/// The skills this API owns, for every other host: the approved list, the drafts, a draft's proving, a decision held
/// to a version, a snapshot to run, a reload and a seed upgrade, all behind the agent's key. The work is
/// <c>SkillHandlers</c>'.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
internal static class SkillEndpoints
{
    /// <summary>Adds the skills routes.</summary>
    public static void MapSkills(this IEndpointRouteBuilder routes)
    {
        var handlers = new SkillHandlers();

        routes.MapGet("/skills", handlers.GetApproved);
        routes.MapPost("/skills/reload", handlers.Reload);
        routes.MapPost("/skills/seed", handlers.Seed);
        routes.MapGet("/skills/drafts", handlers.GetDrafts);
        routes.MapPost("/skills/drafts", handlers.Draft);
        routes.MapGet("/skills/drafts/{name}", handlers.GetDraft);
        routes.MapPost("/skills/drafts/{name}/decide", handlers.Decide);
        routes.MapGet("/skills/{name}/snapshot", handlers.GetSnapshot);
    }
}
