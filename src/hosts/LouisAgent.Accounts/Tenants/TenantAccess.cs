using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Users;
using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.Tenants;

/// <summary>
/// Which tenants a person may work in now, read from the accounts' database each time: they are in the tenant, it is
/// active, and it has the product. A product's settings count for nothing here, only the rows.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed class TenantAccess(AccountsDbContext db, TimeProvider time) : ITenantAccess
{
    /// <inheritdoc />
    public async Task<TenantScope?> FindScopeAsync(string product, string person, string? chosen,
        CancellationToken cancellationToken = default)
    {
        var tenants = OwnAt(product, person);
        if (chosen is not null) tenants = tenants.Where(tenant => tenant.Id == chosen);

        // Two are enough to see that there isn't just one. The id is the row's own, however the choice was written.
        var ids = await tenants.Select(tenant => tenant.Id).OrderBy(id => id).Take(2).ToListAsync(cancellationToken);
        return ids.Count == 1 ? new TenantScope(product, ids[0], person) : null;
    }

    /// <summary>All the tenants this person may work in at this product now, by name.</summary>
    public async Task<IReadOnlyList<Tenant>> ListAsync(string product, string person,
        CancellationToken cancellationToken = default) =>
        await OwnAt(product, person).AsNoTracking().OrderBy(tenant => tenant.Name).ThenBy(tenant => tenant.Id)
            .ToListAsync(cancellationToken);

    /// <summary>The one rule of what is a person's own at a product, for whoever asks to narrow or order.</summary>
    private IQueryable<Tenant> OwnAt(string product, string person)
    {
        var now = time.GetUtcNow();
        var withProduct = db.TenantProducts
            .Where(row => row.ProductId == product && row.Since <= now && (row.Until == null || row.Until > now))
            .Select(row => row.TenantId);
        var withPerson = db.Memberships.Where(row => row.AccountId == person).Select(row => row.TenantId);
        return db.Tenants.Where(tenant => tenant.State == TenantState.Active &&
                                          withPerson.Contains(tenant.Id) && withProduct.Contains(tenant.Id));
    }
}
