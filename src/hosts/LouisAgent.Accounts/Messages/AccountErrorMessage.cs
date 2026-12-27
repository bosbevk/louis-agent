using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages.Holes.Config;
using LouisAgent.Accounts.Messages.Holes.Store;

namespace LouisAgent.Accounts.Messages;

/// <summary>What the accounts library throws when a host or a caller gets its part wrong.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum AccountErrorMessage
{
    [Description("""
                 The request's product isn't set: an account is made only at an address a product lists, and UseCurrentProduct must run before the account routes and the store.
                 """)]
    ProductNotResolved,

    [Description("""
                 The accounts' database holds {Accounts} account(s), and this version changes it with no way back but a copy, so it wasn't upgraded and nothing in it was changed. Stop every copy of the earlier version and take a copy of the database. Then set Accounts:CopyTakenBefore to {Upgrade} and start this one again.
                 """)]
    [Holes(typeof(CopyNeededHoles))]
    CopyNeeded,

    [Description("""
                 {Count} accounts share an email or a user name with another, and from this version each may stand once, so the accounts' database wasn't upgraded and nothing in it was changed. The earlier version still runs on it: give each its own there, then start this one again. By their ids they are: {Ids}
                 """)]
    [Holes(typeof(AccountsDoubledHoles))]
    AccountsDoubled,

    [Description("""
                 The accounts' database can't go back to one tenant for each account: the way back is the copy taken before the upgrade.
                 """)]
    NoWayBack,

    [Description("The accounts' database holds '{Text}', which names no {Choice}.")]
    [Holes(typeof(ChoiceUnknownHoles))]
    ChoiceUnknown,

    [Description("""
                 Call UseLouisAgentAccounts before MapLouisAgentAccounts: a route without the middleware would know neither the product nor the person, so the routes won't map without it.
                 """)]
    UseBeforeMap,

    [Description("Accounts:SqlUrl isn't a connection string the SQL client can read: {Reason}")]
    [Holes(typeof(SqlUrlUnreadableHoles))]
    SqlUrlUnreadable,

    [Description("Accounts:{Provider} needs both its ClientId and its ClientSecret, or neither.")]
    [Holes(typeof(ProviderHalfSetHoles))]
    ProviderHalfSet,

    [Description("""
                 Accounts are on, so Products must name at least one product: the addresses it is reached at, and whom it is for.
                 """)]
    ProductNeeded,

    [Description("""
                 Accounts and the visitors' door can't be on together: leave Api:Door:Identities empty, or Accounts:SqlUrl.
                 """)]
    AccountsWithTheDoor,
}
