using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.IntegrationTests.Store.Upgrade.Earlier;

/// <summary>
/// The user store of the version before memberships: it finds a person inside the request's tenant, and stamps that
/// tenant on a new account. Every request here is in <see cref="Home"/>, as on a host no tenant's row named.
/// </summary>
internal sealed class EarlierAccountUserStore(EarlierAccountsDbContext db) : UserStore<EarlierAccountUser>(db)
{
    /// <summary>The tenant every request is in.</summary>
    public const string Home = "home";

    /// <summary>The person with this email, in the tenant.</summary>
    public override Task<EarlierAccountUser?> FindByEmailAsync(string normalizedEmail,
        CancellationToken cancellationToken = default) =>
        Users.FirstOrDefaultAsync(u => u.TenantId == Home && u.NormalizedEmail == normalizedEmail, cancellationToken);

    /// <summary>The person with this user name, in the tenant.</summary>
    public override Task<EarlierAccountUser?> FindByNameAsync(string normalizedUserName,
        CancellationToken cancellationToken = default) =>
        Users.FirstOrDefaultAsync(u => u.TenantId == Home && u.NormalizedUserName == normalizedUserName,
            cancellationToken);

    /// <summary>Saves a new account, in the tenant unless it names its own.</summary>
    public override Task<IdentityResult> CreateAsync(EarlierAccountUser user,
        CancellationToken cancellationToken = default)
    {
        if (user.TenantId.Length == 0) user.TenantId = Home;
        return base.CreateAsync(user, cancellationToken);
    }
}
