using System.Security.Claims;
using LouisAgent.Accounts.Contracts;
using LouisAgent.Accounts.Store;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace LouisAgent.Accounts.Users;

/// <summary>
/// What the sign-in cookie says about a person: Identity's claims (the id, the name, the email) plus the tenant they
/// are in, so a host reads who opened a session and where from the cookie alone. Someone in no tenant carries none.
/// </summary>
/// <remarks>
/// Identity's own extension point for the principal (Template Method): the base makes the standard claims, this adds
/// one. A claim is signed with the cookie, so a client can't change it, where a tenant the browser sent could be
/// anything.
/// </remarks>
public sealed class AccountClaimsFactory(UserManager<AccountUser> users, IOptions<IdentityOptions> options,
    AccountsDbContext db) : UserClaimsPrincipalFactory<AccountUser>(users, options)
{
    /// <summary>Identity's claims, then the tenant when there is one.</summary>
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AccountUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        string? tenant = await db.FindOnlyTenantAsync(user.Id);
        if (tenant is not null) identity.AddClaim(new Claim(AccountClaims.Tenant, tenant));
        return identity;
    }
}
