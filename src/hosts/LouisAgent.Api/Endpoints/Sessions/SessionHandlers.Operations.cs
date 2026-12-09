using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Answers;
using LouisAgent.Api.Endpoints.Routing;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Sessions;
using LouisAgent.Api.Sessions.Owners;
using LouisAgent.Core.Hosting;
using LouisAgent.SessionStream.Wire.Replies;
using LouisAgent.SessionStream.Wire.Requests;
using CreatedAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    LouisAgent.Api.Endpoints.Answers.CreatedJson<LouisAgent.SessionStream.Wire.Replies.SessionCreatedReply>,
    Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<LouisAgent.Api.Contracts.ApiError>>;
using CancelCreateAnswer = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.Accepted,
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
            return Task.FromResult<CreatedAnswer>(RefuseBadRequest(MessageText.Format(ApiUserText.PeerOperationInvalid)));

        string fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
        return _operations.CreateAsync(HostCaller, operation, fingerprint,
            token => CreateSessionCore(request, sessions, principal, context, door, engines, token),
            reply => (reply.Result as CreatedJson<SessionCreatedReply>)?.Value.SessionId,
            id => sessions.RemoveAsync(id, SessionCaller.Operator),
            () => RefuseBadRequest(MessageText.Format(ApiUserText.PeerOperationCancelled)),
            () => RefuseBadRequest(MessageText.Format(ApiUserText.PeerOperationConflict)),
            () => RefuseBadRequest(MessageText.Format(ApiUserText.PeerOperationsFull)),
            CancellationToken.None);
    }

    /// <summary>Cancels a peer create operation, even before its session exists.</summary>
    public async Task<CancelCreateAnswer> CancelCreate(Guid operation, AgentSessions sessions)
    {
        if (operation == Guid.Empty) return RefuseBadRequest(MessageText.Format(ApiUserText.PeerOperationInvalid));
        bool removed = await _operations.CancelAsync(HostCaller, operation,
            id => sessions.RemoveAsync(id, SessionCaller.Operator));
        return removed
            ? TypedResults.Accepted((string?)null)
            : RefuseBadRequest(MessageText.Format(ApiUserText.PeerOperationsFull));
    }
}
