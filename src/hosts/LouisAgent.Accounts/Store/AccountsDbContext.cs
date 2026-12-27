using LouisAgent.Accounts.Tenants;
using LouisAgent.Accounts.Users;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LouisAgent.Accounts.Store;

/// <summary>
/// The accounts database: Identity's tables for users, their logins, claims and tokens, plus the tenants, who belongs
/// to each and which products each has. An email and a user name are unique across the whole table.
/// </summary>
/// <remarks>
/// Identity's own context (<see cref="IdentityDbContext{TUser}"/>) with three tables beside its own, and its index on
/// the email made unique, as the one on the user name is. That keeps Identity's managers and its migrations as they
/// are; the alternative, our own tables and a user store from scratch, would be the whole of Identity again.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed class AccountsDbContext(DbContextOptions<AccountsDbContext> options)
    : IdentityDbContext<AccountUser>(options)
{
    /// <summary>The longest id of a tenant or a product.</summary>
    private const int IdLength = 64;

    /// <summary>The longest wire name of a choice kept in a column.</summary>
    private const int ChoiceLength = 16;

    /// <summary>The tenants: each customer, and whoever runs the host.</summary>
    public DbSet<Tenant> Tenants => Set<Tenant>();

    /// <summary>Who belongs to which tenant.</summary>
    public DbSet<Membership> Memberships => Set<Membership>();

    /// <summary>Which products each tenant has, and had.</summary>
    public DbSet<TenantProduct> TenantProducts => Set<TenantProduct>();

    /// <summary>
    /// The tenant this account is in; none when it is in none, and none when it is in several, since nobody chose.
    /// </summary>
    public async Task<string?> FindOnlyTenantAsync(string accountId, CancellationToken cancellationToken = default)
    {
        var tenants = await Memberships.Where(m => m.AccountId == accountId).Select(m => m.TenantId)
            .OrderBy(id => id).Take(2).ToListAsync(cancellationToken);
        return tenants.Count == 1 ? tenants[0] : null;
    }

    /// <summary>Identity's tables, then ours, then the email's uniqueness.</summary>
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AccountUser>(user =>
        {
            user.Property(u => u.DisplayName).HasMaxLength(256);
            // Identity indexes the email without making it unique: one account for a person needs it to be.
            user.HasIndex(u => u.NormalizedEmail).HasDatabaseName("EmailIndex").IsUnique();
        });

        builder.Entity<Tenant>(tenant =>
        {
            tenant.ToTable("Tenants");
            tenant.Property(t => t.Id).HasMaxLength(IdLength);
            tenant.Property(t => t.Name).HasMaxLength(256);
            tenant.Property(t => t.State).HasMaxLength(ChoiceLength)
                .HasConversion<WireNameConverter<TenantState>>();
        });

        // A membership goes with its account. A tenant with people or products in it can't be deleted from under them.
        builder.Entity<Membership>(membership =>
        {
            membership.ToTable("Memberships");
            membership.HasKey(m => new
            {
                m.AccountId,
                m.TenantId
            });
            membership.Property(m => m.TenantId).HasMaxLength(IdLength);
            membership.Property(m => m.Role).HasMaxLength(ChoiceLength)
                .HasConversion<WireNameConverter<MembershipRole>>();
            membership.HasOne<AccountUser>().WithMany().HasForeignKey(m => m.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
            membership.HasOne<Tenant>().WithMany().HasForeignKey(m => m.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TenantProduct>(product =>
        {
            product.ToTable("TenantProducts");
            product.HasKey(p => new
            {
                p.TenantId,
                p.ProductId
            });
            product.Property(p => p.TenantId).HasMaxLength(IdLength);
            product.Property(p => p.ProductId).HasMaxLength(IdLength);
            product.HasOne<Tenant>().WithMany().HasForeignKey(p => p.TenantId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
