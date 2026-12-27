using System.Security.Claims;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Api.Endpoints.Routing;

namespace LouisAgent.Api.Sessions;

/// <summary>
/// Who opened a session, when a signed-in person did: their id, and the tenant their request was for, which is empty
/// where the host has no accounts to say. A session a key opened has no opener.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed record SessionOpener(string UserId, string TenantId)
{
    /// <summary>The account this person is, as the audit record names it: their tenant and their user.</summary>
    public TurnPrincipal Principal => new(PrincipalKind.Account, $"{TenantId}/{UserId}");

    /// <summary>The person this request's sign-in names, or null for a call with a key and no person.</summary>
    public static SessionOpener? Of(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated != true) return null;

        string? user = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(user)) return null;

        return new SessionOpener(user, AgentKeyGate.ScopeOf(context)?.Tenant ?? "");
    }
}
