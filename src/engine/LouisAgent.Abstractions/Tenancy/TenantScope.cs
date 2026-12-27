namespace LouisAgent.Abstractions.Tenancy;

/// <summary>Whose work a request is: the product it reached, the customer it is for, and the person.</summary>
/// <param name="Product">The product's id, as <c>Products</c> names it.</param>
/// <param name="Tenant">The customer's id.</param>
/// <param name="Person">The person's account id; none for a visitor, who has no account.</param>
public sealed record TenantScope(string Product, string Tenant, string? Person);
