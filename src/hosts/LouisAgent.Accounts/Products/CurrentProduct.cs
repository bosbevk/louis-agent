using LouisAgent.Abstractions.Tenancy;

namespace LouisAgent.Accounts.Products;

/// <summary>
/// The product this request reached, by the address it came to. It says which product is asked for, never whose data
/// may be read.
/// </summary>
/// <remarks>
/// A class (ADR 0040): it's a thing the request owns and the middleware fills, one per request (scoped), so nothing
/// has to pass it along by hand. Empty at an address no product lists.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed class CurrentProduct
{
    /// <summary>The product's id; empty when the address names none.</summary>
    public string Id { get; private set; } = "";

    /// <summary>The tenant an account made here joins; none, and it joins no tenant.</summary>
    public string? OpenTenant { get; private set; }

    /// <summary>Whether it is a product for whoever runs the host, and not for customers.</summary>
    public bool IsForTheOperator { get; private set; }

    /// <summary>Whether the address named a product.</summary>
    public bool IsSet => Id.Length > 0;

    /// <summary>Fills it in, once per request.</summary>
    internal void Set(string id, ProductOptions product)
    {
        Id = id;
        OpenTenant = product.OpenTenant;
        IsForTheOperator = product.Audience == ProductAudience.Operator;
    }
}
