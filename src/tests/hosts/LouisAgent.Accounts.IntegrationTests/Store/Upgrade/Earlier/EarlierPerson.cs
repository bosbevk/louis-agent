using Microsoft.AspNetCore.Identity;

namespace LouisAgent.Accounts.IntegrationTests.Store.Upgrade.Earlier;

/// <summary>
/// Somebody with an account in the earlier version: the tenant they are in, the email and password they sign in with,
/// and whatever else opens their account.
/// </summary>
internal sealed record EarlierPerson(string Tenant, string Email, string Password)
{
    /// <summary>The name they sign in with; their email unless they have another.</summary>
    public string UserName { get; init; } = Email;

    /// <summary>Their id at Google, when they linked it.</summary>
    public string? GoogleKey { get; init; }

    /// <summary>The key in their authenticator app, when they turned the second step on.</summary>
    public string? AuthenticatorKey { get; init; }

    /// <summary>The passkey they made, if any.</summary>
    public UserPasskeyInfo? Passkey { get; init; }
}
