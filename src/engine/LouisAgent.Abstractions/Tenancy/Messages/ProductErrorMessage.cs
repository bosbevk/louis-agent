using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Tenancy.Messages.Holes;

namespace LouisAgent.Abstractions.Tenancy.Messages;

/// <summary>Why the products' settings can't be right, said as the host starts.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum ProductErrorMessage
{
    [Description("Products:{Product} is a product's id, so it must be lower-case letters, digits and dashes.")]
    [Holes(typeof(ProductHoles))]
    IdNotPlain,

    [Description("Products:{Product}:Hosts must name at least one address the product is reached at.")]
    [Holes(typeof(ProductHoles))]
    NoAddress,

    [Description("""
                 Products:{Product}:Hosts holds '{Host}', which isn't a host name: write the name alone, as in coding.example or 127.0.0.1, an IPv6 address in square brackets.
                 """)]
    [Holes(typeof(ProductHostHoles))]
    NotAHostName,

    [Description("""
                 Products:{Product}:Hosts and Products:{Other}:Hosts both name '{Host}': an address names one product.
                 """)]
    [Holes(typeof(ProductSharedHostHoles))]
    SharedAddress,

    [Description("Products:{Product}:Tenant must name a tenant: a product for the operator has one of its own.")]
    [Holes(typeof(ProductHoles))]
    OperatorNeedsTenant,

    [Description("""
                 Products:{Product}:OpenTenant is only for a product for customers: a product for the operator names none.
                 """)]
    [Holes(typeof(ProductHoles))]
    OperatorWithOpenTenant,

    [Description("""
                 Products:{Product}:Tenant is only for a product for the operator: a product for customers may name an OpenTenant instead.
                 """)]
    [Holes(typeof(ProductHoles))]
    CustomersWithTenant,

    [Description("""
                 Products:{Product}:OpenTenant and Products:{OperatorsProduct}:Tenant both name '{Tenant}': a new account may never join the tenant of a product for the operator.
                 """)]
    [Holes(typeof(ProductSharedTenantHoles))]
    OpenTenantIsOperators,

    [Description("Products:{Product}:{Setting} '{Name}' must be lower-case letters, digits and dashes.")]
    [Holes(typeof(ProductTenantHoles))]
    TenantNotPlain,

    [Description("{Setting} is an id of {Length} characters, and an id has room for {Longest}.")]
    [Holes(typeof(ProductLongIdHoles))]
    IdTooLong,
}
