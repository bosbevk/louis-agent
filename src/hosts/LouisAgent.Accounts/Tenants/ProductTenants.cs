using LouisAgent.Abstractions.Logging;
using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Accounts.Messages;
using LouisAgent.Accounts.Messages.Holes.Store;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Users;
using LouisAgent.Choices;
using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.Tenants;

/// <summary>
/// The tenants the products' settings name, a customers' product's open one and an operator's own, as rows the
/// accounts' database holds. And the tenants no product is left for.
/// </summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
internal static class ProductTenants
{
    /// <summary>
    /// Makes each of these tenants that isn't there yet, named by its id until somebody renames it, and gives it its
    /// product unless it ever had it. What is there stays as it is, so a product somebody took away stays away.
    /// </summary>
    public static async Task AddMissingAsync(AccountsDbContext db, ProductHosts products, DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        foreach (var (id, product) in products.Products)
        {
            if ((product.Tenant ?? product.OpenTenant) is not { } tenant) continue;
            await AddTenantAsync(db, tenant, cancellationToken);
            await AddProductAsync(db, new TenantProduct(tenant, id, now), cancellationToken);
        }
    }

    /// <summary>The tenants that have people and, at this moment, no product, with how many people each has.</summary>
    public static async Task<IReadOnlyList<TenantWithoutProductHoles>> FindWithoutProductAsync(AccountsDbContext db,
        DateTimeOffset now, CancellationToken cancellationToken = default) =>
        await db.Tenants
            .Where(tenant => db.Memberships.Any(m => m.TenantId == tenant.Id) &&
                             !db.TenantProducts.Any(p => p.TenantId == tenant.Id && (p.Until == null || p.Until > now)))
            .OrderBy(tenant => tenant.Id)
            .Select(tenant => new TenantWithoutProductHoles(tenant.Id,
                db.Memberships.Count(m => m.TenantId == tenant.Id)))
            .ToListAsync(cancellationToken);

    /// <summary>Warns of each of these tenants, by its id.</summary>
    public static void LogWithoutProduct(IEnumerable<TenantWithoutProductHoles> tenants, ILogger log)
    {
        foreach (var tenant in tenants)
            log.Log(LogLevel.Warning, AccountLogMessage.TenantWithoutProduct, tenant, tag: "ACCOUNTS");
    }

    /// <summary>Adds the tenant's row, when there is none.</summary>
    private static Task AddTenantAsync(AccountsDbContext db, string tenant, CancellationToken cancellationToken)
    {
        string state = TenantState.Active.Wire();

        // Asking and adding are one statement, and it locks the row's place even while the row isn't there. So of two
        // hosts that start together, the second waits and then finds it.
        return db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO [Tenants] ([Id], [Name], [State])
             SELECT {tenant}, {tenant}, {state}
             WHERE NOT EXISTS (SELECT 1 FROM [Tenants] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {tenant})
             """, cancellationToken);
    }

    /// <summary>Adds the row of a tenant's product, when there is none, not even one that ended.</summary>
    private static Task AddProductAsync(AccountsDbContext db, TenantProduct product,
        CancellationToken cancellationToken) =>
        // One statement that locks the row's place, as with the tenant.
        db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO [TenantProducts] ([TenantId], [ProductId], [Since])
             SELECT {product.TenantId}, {product.ProductId}, {product.Since}
             WHERE NOT EXISTS (SELECT 1 FROM [TenantProducts] WITH (UPDLOCK, HOLDLOCK)
                               WHERE [TenantId] = {product.TenantId} AND [ProductId] = {product.ProductId})
             """, cancellationToken);
}
