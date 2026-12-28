using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages.Holes.Endpoints;
using LouisAgent.Accounts.Messages.Holes.Mail;
using LouisAgent.Accounts.Messages.Holes.Operators;
using LouisAgent.Accounts.Messages.Holes.Store;
using LouisAgent.Accounts.Messages.Holes.Store.Locks;

namespace LouisAgent.Accounts.Messages;

/// <summary>The accounts library's log lines; written to stderr.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum AccountLogMessage
{
    [Description("Mail to {Email}: confirm the account at {Link} (no sender is set up, so this log is the mail)")]
    [Holes(typeof(ConfirmationLinkHoles))]
    ConfirmationLink,

    [Description("Mail to {Email}: reset the password at {Link} (no sender is set up, so this log is the mail)")]
    [Holes(typeof(PasswordResetLinkHoles))]
    PasswordResetLink,

    [Description("Mail to {Email}: the password reset code is {Code} (no sender is set up, so this log is the mail)")]
    [Holes(typeof(PasswordResetCodeHoles))]
    PasswordResetCode,

    [Description("Accounts:SqlUrl isn't set: this instance has no accounts and no sign-in, and no /account route.")]
    NoAccounts,

    [Description("""
                 Accounts:SignInKeysDirectory names no folder, which only Development allows: the keys behind every sign-in are kept wherever ASP.NET Core keeps them for the user running this, if anywhere, so a restart may sign everyone out, and another copy of the program may not know this one's sign-ins.
                 """)]
    SignInKeysFolderNotNamed,

    [Description("""
                 Agent:Scripts:RunAs names no user, so whatever the agent starts runs as the app itself, and nothing keeps the sign-in keys from it. Name a user of its own there, which works on Linux, and start again.
                 """)]
    SignInKeysWithoutRunner,

    [Description("""
                 The sign-in keys' folder holds no key that can be used, and another copy has held the lock {Lock}, to make one, for {Waited}. This start stops.
                 """)]
    [Holes(typeof(FirstSignInKeyWaitHoles))]
    FirstSignInKeyWaitOver,

    [Description("The accounts database is up to date: {Applied} migration(s) applied.")]
    [Holes(typeof(MigratedHoles))]
    Migrated,

    [Description("""
                 The accounts database wasn't upgraded, and nothing in it was changed: {Count} accounts share an email or a user name with another. By their ids: {Ids}
                 """)]
    [Holes(typeof(AccountsDoubledHoles))]
    AccountsDoubled,

    [Description("""
                 The tenant {Tenant} has {Members} member(s) and no product. If its people had a web address of their own, name a product with that address in Products, and name this tenant there: as the product's OpenTenant, or as its Tenant when the product is for the operator. If nobody may join by registering, empty OpenTenant again after that start.
                 """)]
    [Holes(typeof(TenantWithoutProductHoles))]
    TenantWithoutProduct,

    [Description("""
                 Nobody can use this host's admin routes: {Products} product(s) have the operator as their Audience, and Accounts:Operators names {People} account id(s), and it takes at least one of each. The operator signs in at that product's address with a second step; the admin key opens nothing while accounts are on.
                 """)]
    [Holes(typeof(NoOperatorsDoorHoles))]
    NoOperatorsDoor,

    [Description("""
                 Accounts:Operators:{Entry} is the id of no account here, so it makes nobody an operator. On a new database, make the account first, put its id there, and start again.
                 """)]
    [Holes(typeof(OperatorWithoutAccountHoles))]
    OperatorWithoutAccount,

    [Description("""
                 {Count} of the operators Accounts:Operators names have no second step, neither the code from an app nor a passkey, so the admin routes stay closed to them, and an operator can't set up a first one. Take them out of Accounts:Operators and start again. Then have them sign in and set one up on their profile, put them back, and start again.
                 """)]
    [Holes(typeof(OperatorsWithoutSecondStepHoles))]
    OperatorsWithoutSecondStep,

    [Description("""
                 On the operator's account {Account}: {Change}. If they didn't do this themselves, take the account out of Accounts:Operators and start again.
                 """)]
    [Holes(typeof(OperatorSecondStepHoles))]
    OperatorSecondStep,

    [Description("Signing in through {Provider} couldn't start: what it publishes about itself can't be read.")]
    [Holes(typeof(ProviderUnreachableHoles))]
    ProviderUnreachable,
}
