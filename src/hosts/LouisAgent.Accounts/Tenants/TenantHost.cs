using LouisAgent.Abstractions.Tenancy;

namespace LouisAgent.Accounts.Tenants;

/// <summary>
/// The host name a request came to, in the one form a tenant's row names it: lower case, no port, no leading
/// <c>www.</c>, so <c>WWW.Acme.example:8080</c> and <c>acme.example</c> are the same tenant.
/// </summary>
public static class TenantHost
{
    /// <summary>The host as a tenant's row names it, tidied as a product's address is; empty stays empty.</summary>
    public static string Normalize(string? host) => ProductHosts.Tidy(host);
}
