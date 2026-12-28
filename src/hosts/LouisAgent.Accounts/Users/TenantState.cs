namespace LouisAgent.Accounts.Users;

/// <summary>Whether a tenant can be worked in.</summary>
public enum TenantState
{
    /// <summary>It can: what a new tenant is.</summary>
    Active,

    /// <summary>Its people are kept, and nobody works in it until it is active again.</summary>
    Paused,
}
