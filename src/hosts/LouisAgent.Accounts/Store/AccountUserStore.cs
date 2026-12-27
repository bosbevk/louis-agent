using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Products;
using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace LouisAgent.Accounts.Store;

/// <summary>
/// Identity's user store, where a new account also joins the open tenant of the product it was made at, so Identity's
/// own register route puts people in the right tenant without knowing tenants exist. Without a product it refuses.
/// </summary>
/// <remarks>
/// A subclass of <see cref="UserStore{TUser}"/> that overrides the one call where the tenant matters (Template
/// Method, Identity's own extension point): finding a person, the managers, the endpoints and the rest of the store
/// stay Identity's, across the whole table.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed class AccountUserStore(AccountsDbContext db, CurrentProduct product, TimeProvider? time = null)
    : UserStore<AccountUser>(db)
{
    /// <summary>
    /// Saves a new account, stamped with the time unless the caller set it, and its membership in the same save, so
    /// there is never one without the other. At a product with no open tenant it joins none.
    /// </summary>
    public override Task<IdentityResult> CreateAsync(AccountUser user, CancellationToken cancellationToken = default)
    {
        if (!product.IsSet)
            throw new InvalidOperationException(MessageText.Format(AccountErrorMessage.ProductNotResolved));

        if (user.CreatedAt == default) user.CreatedAt = (time ?? TimeProvider.System).GetUtcNow();
        if (product.OpenTenant is { } tenant) db.Memberships.Add(new Membership(user.Id, tenant));
        return base.CreateAsync(user, cancellationToken);
    }
}
