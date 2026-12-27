using LouisAgent.Abstractions.Settings;

namespace LouisAgent.Abstractions.Tenancy;

/// <summary>
/// One product's settings, <c>Products:{id}</c>: the addresses it is reached at, the agent and the toolsets that are
/// its own, whom it is for and its tenant. An operator's product names <see cref="Tenant"/>; a customers' one may name
/// <see cref="OpenTenant"/>.
/// </summary>
public sealed class ProductOptions
{
    private string? _identity;
    private string? _tenant;
    private string? _openTenant;

    /// <summary>The section the products are read from, a key per product's id; empty names no product.</summary>
    public const string Section = "Products";

    /// <summary>The longest id of a product or a tenant: the room the accounts' database has for one.</summary>
    public const int LongestId = 64;

    /// <summary>The host names the product is reached at, without a port; a leading www. counts as none.</summary>
    public IReadOnlyList<string> Hosts { get; set; } = [];

    /// <summary>The identity that is the product's own agent; none leaves it to the host.</summary>
    public string? Identity
    {
        get => _identity;
        set => _identity = SettingText.Given(value);
    }

    /// <summary>The toolsets that are the product's own.</summary>
    public IReadOnlyList<string> Toolsets { get; set; } = [];

    /// <summary>Whom the product is for.</summary>
    public ProductAudience Audience { get; set; } = ProductAudience.Customers;

    /// <summary>The tenant of a product for the operator.</summary>
    public string? Tenant
    {
        get => _tenant;
        set => _tenant = SettingText.Given(value);
    }

    /// <summary>The tenant a new account made at a customers' product joins; none, and it joins no tenant.</summary>
    public string? OpenTenant
    {
        get => _openTenant;
        set => _openTenant = SettingText.Given(value);
    }
}
