using System.Security.Claims;
using LouisAgent.Abstractions.Sessions;
using LouisAgent.Accounts.Contracts;

namespace LouisAgent.Api.Sessions;

/// <summary>
/// Who opened a session, when a signed-in person did: their id and their tenant, which is empty for someone in none,
/// read from the cookie's claims. A session a key opened has no opener.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed record SessionOpener(string UserId, string TenantId)
{
    /// <summary>The account this person is, as the audit record names it: their tenant and their user.</summary>
    public TurnPrincipal Principal => new(PrincipalKind.Account, $"{TenantId}/{UserId}");

    /// <summary>The opener the request's principal names, or null for a call with a key and no person.</summary>
    public static SessionOpener? Of(ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true) return null;

        string? user = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(user)) return null;

        return new SessionOpener(user, principal.FindFirstValue(AccountClaims.Tenant) ?? "");
    }
}
