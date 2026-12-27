using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages.Holes.Config;

namespace LouisAgent.Accounts.Messages;

/// <summary>What the accounts library throws when a host or a caller gets its part wrong.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum AccountErrorMessage
{
    [Description("An account needs a tenant: nothing runs without one.")]
    TenantRequired,

    [Description("The request's tenant isn't set: UseTenant must run before the account routes and the store.")]
    TenantNotResolved,

    [Description("""
                 Call UseLouisAgentAccounts before MapLouisAgentAccounts: a route without the tenant and the sign-in middleware would land in no tenant at all, so the routes won't map without them.
                 """)]
    UseBeforeMap,

    [Description("Accounts:SqlUrl isn't a connection string the SQL client can read: {Reason}")]
    [Holes(typeof(SqlUrlUnreadableHoles))]
    SqlUrlUnreadable,

    [Description("Accounts:{Provider} needs both its ClientId and its ClientSecret, or neither.")]
    [Holes(typeof(ProviderHalfSetHoles))]
    ProviderHalfSet,

    [Description("Accounts:DefaultTenant '{Tenant}' must be lower-case letters, digits and dashes.")]
    [Holes(typeof(TenantNotPlainHoles))]
    TenantNotPlain,

    [Description("""
                 Accounts are on, so Products must name at least one product: the addresses it is reached at, and whom it is for.
                 """)]
    ProductNeeded,

    [Description("""
                 Accounts and the visitors' door can't be on together: leave Api:Door:Identities empty, or Accounts:SqlUrl.
                 """)]
    AccountsWithTheDoor,
}
