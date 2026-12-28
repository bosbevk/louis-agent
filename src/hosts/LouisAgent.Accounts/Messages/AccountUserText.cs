using System.ComponentModel;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages.Holes.Endpoints;

namespace LouisAgent.Accounts.Messages;

/// <summary>What the account routes answer a person when a request can't be done as asked.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
public enum AccountUserText
{
    [Description("A name is at most {Max} characters.")]
    [Holes(typeof(DisplayNameTooLongHoles))]
    DisplayNameTooLong,

    [Description("An email address is at most {Max} characters.")]
    [Holes(typeof(EmailTooLongHoles))]
    EmailTooLong,

    [Description("This email address has a character that can't be used.")]
    EmailCharacterNotAllowed,

    [Description("{Field} must be given.")]
    [Holes(typeof(FieldMissingHoles))]
    FieldMissing,

    [Description("Signing in gives a cookie: ask for one with useCookies=true, or useSessionCookies=true for one that " +
                 "ends with the browser.")]
    CookieNotAskedFor,

    [Description("This is the last way into the account: set a password first.")]
    LastWayIn,

    [Description("This account already has a password; change it instead.")]
    HasPasswordAlready,

    [Description("The passkey couldn't be added: {Reason}")]
    PasskeyRefused,

    [Description("The most passkeys an account can have is {Max}. Take one off first, then add the new one.")]
    [Holes(typeof(PasskeysAtLimitHoles))]
    PasskeysAtLimit,

    [Description("This isn't the new app's code. Type the one it shows now.")]
    AuthenticatorCodeWrong,

    [Description("This key can't be used any more, and nothing has changed. Press Set up an authenticator app again for a new one.")]
    AuthenticatorProposalGone,

    [Description("""
                 This account runs the site, so its second step can only be changed soon after signing in with it. Sign out, then sign in again with your passkey, the code from your app or a recovery code. If you have none of these, take the account out of Accounts:Operators in the site's settings and start the site again. Then set up the second step here, put the account back, and start it once more.
                 """)]
    SecondStepNeeded,
}
