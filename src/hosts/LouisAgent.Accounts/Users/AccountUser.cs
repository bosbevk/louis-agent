using LouisAgent.Accounts.Tenants;
using Microsoft.AspNetCore.Identity;

namespace LouisAgent.Accounts.Users;

/// <summary>
/// A person with an account: Identity's user (id, email, password hash, lockout, confirmed or not) plus the name they
/// go by, and when the account was made. Which tenants they are in is a <see cref="Membership"/> each.
/// </summary>
/// <remarks>
/// A class, not a record (ADR 0040): Identity changes it over time (a confirmed email, a new hash, a lockout), and EF
/// Core maps it. The subclass is how Identity is extended, as its docs say; the alternative, our own user type over
/// every Identity interface, would be weeks of work for the same table.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0040-records-for-values-classes-for-things.md">ADR 0040: records for values, classes for things</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public sealed class AccountUser : IdentityUser
{
    /// <summary>What the person likes to be called; nothing until they say.</summary>
    public string? DisplayName { get; set; }

    /// <summary>When the account was made, in UTC (ADR 0046).</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>A new account, signing in with its email.</summary>
    public static AccountUser New(string email, DateTimeOffset now) => new()
    {
        UserName = email.Trim(),
        Email = email.Trim(),
        CreatedAt = now.ToUniversalTime()
    };
}
