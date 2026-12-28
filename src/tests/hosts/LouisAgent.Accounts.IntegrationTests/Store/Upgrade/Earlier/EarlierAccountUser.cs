using Microsoft.AspNetCore.Identity;

namespace LouisAgent.Accounts.IntegrationTests.Store.Upgrade.Earlier;

/// <summary>An account as the version before memberships kept it: inside one tenant, named on its own row.</summary>
internal sealed class EarlierAccountUser : IdentityUser
{
    /// <summary>The one tenant the account was in.</summary>
    public string TenantId { get; set; } = "";

    /// <summary>What the person likes to be called.</summary>
    public string? DisplayName { get; set; }

    /// <summary>When the account was made.</summary>
    public DateTimeOffset CreatedAt { get; set; }
}
