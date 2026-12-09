using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Core.Hosting;

namespace LouisAgent.Api.Endpoints.Sessions;

/// <summary>
/// A chat's sessions: opened with the toolsets, role and LLM profile they keep, read, cancelled, deleted, and each
/// message answered as a stream of events, the work <c>SessionHandlers</c>'; and the person's answers to the chat's
/// requests for approval, each recorded on its own and the chat gone on with once none waits, <c>ApprovalHandlers</c>'.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0039-api-routes-under-v1.md">ADR 0039: the API routes live under /v1</seealso>
internal static class SessionEndpoints
{
    /// <summary>Adds the session routes.</summary>
    public static void MapSessions(this IEndpointRouteBuilder routes, AgentHostContext host)
    {
        var handlers = new SessionHandlers(host, routes.ServiceProvider.GetRequiredService<ApiLimits>());

        routes.MapPost("/sessions", handlers.CreateSession);
        routes.MapDelete("/sessions/operations/{operation:guid}", handlers.CancelCreate)
            .WithAccess(RouteAccess.HostKey);
        routes.MapGet("/sessions/{id}", handlers.GetSession);
        routes.MapGet("/sessions/{id}/work", handlers.GetSessionWork);
        routes.MapDelete("/sessions/{id}", handlers.DeleteSession);
        routes.MapPost("/sessions/{id}/cancel", handlers.CancelSession);
        routes.MapPost("/sessions/{id}/messages", handlers.SendMessage);

        var approvals = new ApprovalHandlers(host);
        routes.MapGet("/sessions/{id}/approvals", approvals.States);
        routes.MapPost("/sessions/{id}/approvals/continue", approvals.GoOn);
        routes.MapPost("/sessions/{id}/approvals/{requestId}/answer", approvals.Answer);
        routes.MapPost("/sessions/{id}/skills/{name}/decide", approvals.Decide);
    }
}
