using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages.Holes.Config;
using LouisAgent.Accounts.Messages.Holes.Operators;
using LouisAgent.Accounts.Messages.Holes.SignInKeys;
using LouisAgent.Accounts.Messages.Holes.Store;
using LouisAgent.Accounts.Messages.Holes.Store.Locks;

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
                 Accounts are on, so Accounts:SignInKeysDirectory must name the folder the keys behind every sign-in are kept in: one that lasts through a restart, and that only the app's own user can reach. Only Development starts without one.
                 """)]
    SignInKeysFolderNeeded,

    [Description("""
                 The sign-in keys' folder {Folder} must be the app's alone, and it isn't certain that {Runner}, the user Agent:Scripts:RunAs names, can't reach it. Make the app's own user its owner, with mode 700, or name another folder in Accounts:SignInKeysDirectory, and start again.
                 """)]
    [Holes(typeof(SignInKeysFolderSharedHoles))]
    SignInKeysFolderShared,

    [Description("""
                 It isn't certain that {Runner}, the user Agent:Scripts:RunAs names, can't put a folder of its own in the place of the sign-in keys' folder {Folder}: the way there goes through {Above}, which must be the app's own user's or root's, with nobody else writing in it. Change that, or name a folder that lies somewhere else in Accounts:SignInKeysDirectory, and start again.
                 """)]
    [Holes(typeof(SignInKeysFolderAboveSharedHoles))]
    SignInKeysFolderAboveShared,

    [Description("""
                 The sign-in keys can't be kept in {Folder}, the folder Accounts:SignInKeysDirectory names: {Reason}
                 """)]
    [Holes(typeof(SignInKeysFolderUnusableHoles))]
    SignInKeysFolderUnusable,

    [Description("""
                 This copy waited {Waited} for its turn to make the first sign-in key, and another copy still has it, so this one stopped, and made no key: two first keys would sign people out. Start it again. If it stops here again, stop the copy that holds the lock {Lock} in the accounts' database, and see that it can write in the folder Accounts:SignInKeysDirectory names.
                 """)]
    [Holes(typeof(FirstSignInKeyWaitHoles))]
    FirstSignInKeyWaitOver,

    [Description("""
                 The sign-in keys' folder {Folder}{FolderLeadsTo}, from Accounts:SignInKeysDirectory, lies inside Agent:WorkspaceRoot {Workspace}{WorkspaceLeadsTo}, where the agent's file tools work: name a folder outside the workspace.
                 """)]
    [Holes(typeof(SignInKeysInsideWorkspaceHoles))]
    SignInKeysInsideWorkspace,

    [Description("""
                 Agent:WorkspaceRoot is empty, so the sign-in keys' folder can't be shown to lie outside the agent's workspace: name the workspace, as a host's settings do.
                 """)]
    SignInKeysWithoutWorkspace,

    [Description("""
                 {Folder} couldn't be followed to where it leads, so the sign-in keys' folder can't be shown to lie outside Agent:WorkspaceRoot: {Error}
                 """)]
    [Holes(typeof(SignInKeysFolderNotFollowedHoles))]
    SignInKeysFolderNotFollowed,

    [Description("""
                 Accounts:SignInKeysCheckTimeout is '{Given}', and must be a time from {Shortest} to {Longest}: how long the start waits for each check that the sign-in keys' folder is the app's alone. An answer that comes later stops the start, and no value leaves the checks out.
                 """)]
    [Holes(typeof(SignInKeysCheckTimeoutHoles))]
    SignInKeysCheckTimeoutOutOfRange,

    [Description("""
                 Accounts:MaxPasskeys is '{Given}', and must be a whole number from {Lowest} to {Highest}: the most passkeys an account may have.
                 """)]
    [Holes(typeof(MaxPasskeysHoles))]
    MaxPasskeysOutOfRange,

    [Description("""
                 Accounts:SecondStepMaxAge is '{Given}', and must be a time from {Shortest} to {Longest}: how long after a second step the operator's routes still answer, before they ask for a new sign-in.
                 """)]
    [Holes(typeof(SecondStepMaxAgeHoles))]
    SecondStepMaxAgeOutOfRange,

    [Description("""
                 Accounts:RecoveryMaxAge is '{Given}', and must be a time from {Shortest} to {Longest}: how long after signing in with a recovery code an operator may set up a new second step.
                 """)]
    [Holes(typeof(SecondStepMaxAgeHoles))]
    RecoveryMaxAgeOutOfRange,

    [Description("""
                 Accounts and the visitors' door can't be on together: leave Api:Door:Identities empty, or Accounts:SqlUrl.
                 """)]
    AccountsWithTheDoor,
}
