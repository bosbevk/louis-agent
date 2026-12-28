namespace LouisAgent.Accounts.IntegrationTests.Store.Upgrade.Earlier;

/// <summary>A tenant as the version before memberships kept it, with the host name that led to it.</summary>
internal sealed class EarlierTenant
{
    /// <summary>The tenant's id.</summary>
    public string Id { get; set; } = "";

    /// <summary>The name people see.</summary>
    public string Name { get; set; } = "";

    /// <summary>The host name that belonged to it, or none.</summary>
    public string? Host { get; set; }
}
