using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Answers;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Core.Hosting;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using CreatedAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    LouisAgent.Api.Endpoints.Answers.CreatedJson<LouisAgent.SessionStream.Wire.Replies.SessionCreatedReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;

namespace LouisAgent.Api.Endpoints.Sessions;

internal sealed partial class SessionHandlers
{
    /// <summary>The peer identity accepted by this instance's single host-key gate.</summary>
    private const string HostCaller = "host-key";

    /// <summary>Opens a normal session or replays the authenticated peer's create operation.</summary>
    public Task<CreatedAnswer> CreateSession(CreateSessionRequest? request, AgentSessions sessions,
        ClaimsPrincipal principal, HttpContext context, OpenDoor door, AgentEngineFactory engines)
    {
        if (!context.Request.Headers.TryGetValue(CreateSessionRequest.OperationHeader, out var header))
            return CreateSessionCore(request, sessions, principal, context, door, engines);
        if (!AgentKeyGate.IsKeyed(context) || header.Count != 1 ||
            !Guid.TryParseExact(header[0], "D", out Guid operation) || operation == Guid.Empty)
            return Task.FromResult<CreatedAnswer>(RefuseBadRequest("A peer session operation requires a host key and UUID."));

        string fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
        return _operations.CreateAsync(HostCaller, operation, fingerprint,
            () => CreateSessionCore(request, sessions, principal, context, door, engines),
            reply => (reply.Result as CreatedJson<SessionCreatedReply>)?.Value.SessionId,
            id => sessions.RemoveAsync(id, SessionCaller.Operator),
            () => RefuseBadRequest("The peer session operation was cancelled."),
            () => RefuseBadRequest("The peer session operation id belongs to a different request."),
            () => RefuseBadRequest("Too many peer session operations are in progress or retained."),
            CancellationToken.None);
    }

    /// <summary>Cancels a peer create operation, even before its session exists.</summary>
    public async Task<IResult> CancelCreate(Guid operation, AgentSessions sessions)
    {
        if (operation == Guid.Empty) return RefuseBadRequest("A peer session operation requires a UUID.");
        bool removed = await _operations.CancelAsync(HostCaller, operation,
            id => sessions.RemoveAsync(id, SessionCaller.Operator));
        return removed ? TypedResults.NoContent() : RefuseBadRequest("Too many peer session operations are retained.");
    }
}
