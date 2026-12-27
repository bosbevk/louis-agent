using LouisAgent.Abstractions.Tenancy;
using LouisAgent.Accounts.Users;

namespace LouisAgent.Accounts.Tenants;

/// <summary>
/// This tenant has this product, from when and until when. There is one row for a tenant and a product: a product taken
/// away gets its end here, and the row stays.
/// </summary>
/// <remarks>A class (ADR 0040): EF Core maps it, and a product is given and taken away over its life.</remarks>
/// <param name="tenantId">The tenant: the id of its <see cref="Tenant"/>.</param>
/// <param name="productId">The product: its key in the host's <see cref="ProductOptions.Section"/> section.</param>
/// <param name="since">When the tenant got it.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed class TenantProduct(string tenantId, string productId, DateTimeOffset since)
{
    /// <summary>The tenant that has it.</summary>
    public string TenantId { get; private set; } = tenantId;

    /// <summary>The product it has.</summary>
    public string ProductId { get; private set; } = productId;

    /// <summary>When the tenant got it, in UTC (ADR 0046).</summary>
    public DateTimeOffset Since { get; set; } = since.ToUniversalTime();

    /// <summary>When it was taken away, in UTC; none while the tenant has it.</summary>
    public DateTimeOffset? Until { get; set; }
}
