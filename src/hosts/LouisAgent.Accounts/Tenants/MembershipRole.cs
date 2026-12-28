namespace LouisAgent.Accounts.Tenants;

/// <summary>What a person is in a tenant they belong to.</summary>
public enum MembershipRole
{
    /// <summary>One of its people: what a new account and an upgraded one are.</summary>
    Member,

    /// <summary>One who runs it.</summary>
    Owner,
}
