using LouisAgent.Accounts.Users;

namespace LouisAgent.Accounts.Tenants;

/// <summary>
/// This person belongs to this tenant. A person has one account and one of these for each tenant they are in, or none.
/// </summary>
/// <remarks>
/// A class (ADR 0040): EF Core maps it, and what a person is in a tenant changes. The row lives and goes with the
/// account.
/// </remarks>
/// <param name="accountId">The person: the id of their <see cref="AccountUser"/>.</param>
/// <param name="tenantId">The tenant: the id of its <see cref="Tenant"/>.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed class Membership(string accountId, string tenantId)
{
    /// <summary>The person's account.</summary>
    public string AccountId { get; private set; } = accountId;

    /// <summary>The tenant they are in.</summary>
    public string TenantId { get; private set; } = tenantId;

    /// <summary>What they are there; a member until somebody says owner.</summary>
    public MembershipRole Role { get; set; } = MembershipRole.Member;
}
