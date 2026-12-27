using LouisAgent.Accounts.Tenants;

namespace LouisAgent.Accounts.Users;

/// <summary>
/// A customer: a household, a company, or whoever runs the host. People belong to it, and it has products; it is
/// never named by an address.
/// </summary>
/// <remarks>
/// A class (ADR 0040): EF Core maps it, and a tenant's name and state change over its life. Tenancy is data, not
/// deployment: one database, a <see cref="Membership"/> for each of its people, and a second tenant is a row.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed class Tenant
{
    /// <summary>A short id in lower case, such as <c>acme</c>; what a membership and a product's row point at.</summary>
    public string Id { get; set; } = "";

    /// <summary>The name people see.</summary>
    public string Name { get; set; } = "";

    /// <summary>Whether it can be worked in; active until somebody pauses it.</summary>
    public TenantState State { get; set; } = TenantState.Active;
}
