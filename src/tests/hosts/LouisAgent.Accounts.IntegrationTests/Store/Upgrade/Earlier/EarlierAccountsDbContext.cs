using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.IntegrationTests.Store.Upgrade.Earlier;

/// <summary>
/// The accounts database as the version before memberships read and wrote it. It is a copy, kept as that version was,
/// so it never changes with the program.
/// </summary>
internal sealed class EarlierAccountsDbContext(DbContextOptions<EarlierAccountsDbContext> options)
    : IdentityDbContext<EarlierAccountUser>(options)
{
    /// <summary>The tenants, each on its host.</summary>
    public DbSet<EarlierTenant> Tenants => Set<EarlierTenant>();

    /// <summary>Identity's tables, the tenants, and the tenant on every account.</summary>
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<EarlierTenant>().ToTable("Tenants");
        builder.Entity<EarlierAccountUser>().HasOne<EarlierTenant>().WithMany().HasForeignKey(u => u.TenantId);
    }
}
