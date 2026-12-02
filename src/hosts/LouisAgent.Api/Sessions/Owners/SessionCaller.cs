using LouisAgent.Api.Contracts;
using LouisAgent.Api.Endpoints.Routing;
using Microsoft.AspNetCore.Http;

namespace LouisAgent.Api.Sessions.Owners;

/// <summary>
/// Who is calling a chat's route: the key, which reaches every chat; a signed-in person; or a visitor with the secret
/// their chat was given, if they sent it.
/// </summary>
/// <param name="Keyed">The call came with the agent's key.</param>
/// <param name="UserId">The signed-in person's id, read from the cookie's claims; none for anyone else.</param>
/// <param name="Secret">The chat's secret the call sent in its header; none when it sent none.</param>
public sealed record SessionCaller(bool Keyed, string? UserId = null, string? Secret = null)
{
    /// <summary>The operator, with the key: every chat answers to them.</summary>
    public static readonly SessionCaller Operator = new(true);

    /// <summary>Who this request is: the key the gate saw, the person its claims name, the secret it sent.</summary>
    public static SessionCaller Of(HttpContext context)
    {
        if (AgentKeyGate.IsKeyed(context)) return Operator;
        string? secret = context.Request.Headers[ApiHeaders.ChatSecret].FirstOrDefault();
        return new SessionCaller(false, SessionOpener.Of(context.User)?.UserId, secret);
    }
}
